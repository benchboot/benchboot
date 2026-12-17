<#
.SYNOPSIS
    Copia para o pendrive a ISO do Windows 10 ou 11 já com a última atualização cumulativa.

.DESCRIPTION
    Padrão (-Fonte Atualizada): baixa a ISO pt-BR x64 (Home e Pro) dos Releases do repositório
    privado benchboot/bb-live, que só a equipe técnica acessa. A ISO vem em
    partes: o script confere o SHA-256 de cada parte, junta e confere a ISO inteira.
    Requer GitHub CLI autenticado (gh auth login) com acesso a esse repositório.

    -Fonte Microsoft: baixa a ISO oficial direto da Microsoft pelo Fido (GPL-3.0, autor do
    Rufus). Ela vem sem as atualizações do mês. Também é o caminho usado quando não há acesso
    ao repositório privado.

    Uso interno: cada máquina instalada precisa de licença do Windows.

.EXAMPLE
    .\tools\baixar-windows.ps1 -Destino E:\ -Windows 11
.EXAMPLE
    .\tools\baixar-windows.ps1 -Destino E:\ -Windows 10 -Fonte Microsoft
#>
[CmdletBinding()]
param(
    [string]$Destino,
    [ValidateSet('10', '11')][string]$Windows = '11',
    [ValidateSet('Atualizada', 'Microsoft')][string]$Fonte = 'Atualizada',
    [string]$Idioma = 'Brazilian Portuguese',
    [string]$RepoWindows = 'benchboot/bb-live'
)

function Select-ReleaseWindows {
    # Tags no formato win11-v<build>.<revisão>.<n>: a maior versão é a mais atualizada.
    param([string[]]$Tags, [ValidateSet('10', '11')][string]$Windows)
    $padrao = '^win{0}-v(\d+\.\d+\.\d+)$' -f $Windows
    $Tags | Where-Object { $_ -match $padrao } |
        Sort-Object { [version]($_ -replace '^win\d+-v', '') } -Descending |
        Select-Object -First 1
}

function ConvertFrom-Sha256Sums {
    param([AllowEmptyString()][string]$Texto)
    $r = @{}
    foreach ($linha in $Texto -split "`r?`n") {
        if ($linha -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') { $r[$Matches[2].Trim()] = $Matches[1].ToLower() }
    }
    $r
}

function Join-PartesIso {
    # Confere cada parte, junta em ordem numérica e confere a ISO inteira. Devolve o caminho da ISO.
    param([string]$Pasta, [string]$NomeIso, [hashtable]$Hashes)
    if (-not $Hashes.ContainsKey($NomeIso)) { throw [IO.InvalidDataException]::new("Sem SHA-256 publicado para $NomeIso.") }
    $partes = Get-ChildItem $Pasta -File | Where-Object { $_.Name -match ('^' + [regex]::Escape($NomeIso) + '\.\d{3}$') } |
        Sort-Object { [int]$_.Extension.TrimStart('.') }
    if (-not $partes) { throw "Nenhuma parte de $NomeIso encontrada." }
    foreach ($p in $partes) {
        $h = (Get-FileHash $p.FullName -Algorithm SHA256).Hash.ToLower()
        if (-not $Hashes.ContainsKey($p.Name) -or $Hashes[$p.Name] -ne $h) { throw [IO.InvalidDataException]::new("Parte $($p.Name) com hash diferente do publicado. Baixe de novo.") }
    }
    $iso = Join-Path $Pasta $NomeIso
    $saida = [IO.File]::Create($iso)
    try {
        foreach ($p in $partes) {
            $entrada = [IO.File]::OpenRead($p.FullName)
            try { $entrada.CopyTo($saida, 4MB) } finally { $entrada.Dispose() }
        }
    } finally { $saida.Dispose() }
    if ((Get-FileHash $iso -Algorithm SHA256).Hash.ToLower() -ne $Hashes[$NomeIso]) {
        # Apagar é só limpeza: se falhar, o erro de integridade ainda precisa subir.
        try { Remove-Item $iso -Force -ErrorAction Stop } catch { Write-Warning "Não deu para apagar ${iso}: $_" }
        throw [IO.InvalidDataException]::new("O hash de $NomeIso remontada não confere. Baixe de novo.")
    }
    $iso
}

function Get-WindowsAtualizado {
    param([string]$Destino, [string]$Windows, [string]$RepoWindows)
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Instale o GitHub CLI: winget install GitHub.cli' }
    $tags = @(gh api "repos/$RepoWindows/releases?per_page=100" --paginate --jq '.[] | select(.draft | not) | .tag_name' 2>$null)
    if ($LASTEXITCODE -ne 0) { throw "Sem acesso a $RepoWindows (rode 'gh auth login' com uma conta da equipe técnica)." }
    $tag = Select-ReleaseWindows -Tags $tags -Windows $Windows
    if (-not $tag) { throw "Nenhum Release do Windows $Windows em $RepoWindows ainda." }

    # Pasta própria de cada execução: dois downloads ao mesmo tempo não apagam os arquivos um do outro.
    $temp = Join-Path ([IO.Path]::GetTempPath()) "benchboot-windows$Windows-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Path $temp | Out-Null
    try {
        Write-Host "Baixando Windows $Windows atualizado ($tag)..."
        gh release download $tag --repo $RepoWindows --dir $temp
        if ($LASTEXITCODE -ne 0) { throw "Falha ao baixar o Release $tag." }
        $manifesto = Get-Content (Join-Path $temp 'manifesto.json') -Raw | ConvertFrom-Json
        $hashes = ConvertFrom-Sha256Sums -Texto (Get-Content (Join-Path $temp 'SHA256SUMS') -Raw)
        $iso = Join-PartesIso -Pasta $temp -NomeIso $manifesto.iso -Hashes $hashes
        Move-Item $iso (Join-Path $Destino $manifesto.iso) -Force
        Write-Host "OK  $($manifesto.iso) (build $($manifesto.build))" -ForegroundColor Green
    } finally {
        Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Get-WindowsMicrosoft {
    param([string]$Destino, [string]$Windows, [string]$Idioma)
    $fido = Join-Path $env:TEMP 'Fido.ps1'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/pbatard/Fido/raw/master/Fido.ps1' -OutFile $fido
    $url = & powershell -NoProfile -ExecutionPolicy Bypass -File $fido -Win $Windows -Rel Latest -Ed Pro -Lang $Idioma -Arch x64 -GetUrl
    $url = ($url | Where-Object { $_ -match '^https://' } | Select-Object -Last 1)
    if (-not $url) { throw 'O Fido não retornou um link da Microsoft.' }
    $arquivo = Join-Path $Destino "Windows$Windows-x64-PTBR.iso"
    Write-Host "Baixando Windows $Windows da Microsoft (sem as atualizações do mês) para $arquivo ..."
    Start-BitsTransfer -Source $url -Destination $arquivo
    Write-Host 'Concluído.' -ForegroundColor Green
}

# Importado com ponto (testes): só define as funções.
if ($MyInvocation.InvocationName -eq '.') { return }

$ErrorActionPreference = 'Stop'
if (-not $Destino) { throw 'Informe -Destino (por exemplo, E:\).' }
New-Item -ItemType Directory -Force -Path $Destino | Out-Null
if ($Fonte -eq 'Microsoft') {
    Get-WindowsMicrosoft -Destino $Destino -Windows $Windows -Idioma $Idioma
    return
}
try {
    Get-WindowsAtualizado -Destino $Destino -Windows $Windows -RepoWindows $RepoWindows
} catch {
    # Falha de integridade é sinal de arquivo corrompido ou adulterado: para tudo, sem plano B.
    if ($_.Exception -is [IO.InvalidDataException]) { throw }
    Write-Warning "ISO atualizada indisponível: $_"
    Write-Warning 'Usando a ISO oficial da Microsoft, que vem sem as atualizações do mês.'
    Get-WindowsMicrosoft -Destino $Destino -Windows $Windows -Idioma $Idioma
}
