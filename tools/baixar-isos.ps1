<#
.SYNOPSIS
    Baixa dos Releases do GitHub todas as ISOs do pendrive BenchBoot e confere os hashes.

.DESCRIPTION
    - Linux Live do Release vX.Y.Z do repositório público (padrão: a maior versão estável).
    - WinPE do Release de mesma versão no repositório privado benchboot/bb-live
      (a ISO do WinPE não pode ser redistribuída publicamente). Sem acesso a ele, o WinPE é pulado.
    - ISOs de terceiros do Release isos-vX.Y.Z de maior versão do repositório público.
    Remonta o WinPE se ele vier dividido em partes .7z.
    Requer GitHub CLI autenticado (gh auth login) com acesso ao repositório privado e, para
    partes .7z, o 7-Zip. Toda ISO precisa ter SHA-256 publicado; sem hash, não é copiada.

.EXAMPLE
    .\tools\baixar-isos.ps1 -Destino E:\          # raiz do pendrive Ventoy
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Destino,
    [string]$Versao,
    [string]$Repo = 'benchboot/benchboot',
    [string]$RepoWinPE = 'benchboot/bb-live'
)
$ErrorActionPreference = 'Stop'
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Instale o GitHub CLI: winget install GitHub.cli' }
New-Item -ItemType Directory -Force -Path $Destino | Out-Null

$releases = gh release list --repo $Repo --limit 200 --json tagName | ConvertFrom-Json

function Get-MaiorVersao([string]$Prefixo) {
    # Só versões estáveis (sem -beta etc.), ordenadas por SemVer
    $releases | Where-Object { $_.tagName -match "^$([regex]::Escape($Prefixo))(\d+\.\d+\.\d+)$" } |
        Sort-Object { [version]($_.tagName.Substring($Prefixo.Length)) } -Descending |
        Select-Object -First 1 -ExpandProperty tagName
}
if (-not $Versao) { $Versao = Get-MaiorVersao 'v' }
$terceiros = Get-MaiorVersao 'isos-v'

$temp = Join-Path $env:TEMP 'benchboot-isos'
Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $temp | Out-Null

if ($Versao) {
    Write-Host "Baixando ISOs BenchBoot da versão $Versao..."
    gh release download $Versao --repo $Repo --dir $temp
    Write-Host "Baixando WinPE da versão $Versao (repositório privado $RepoWinPE)..."
    gh release download $Versao --repo $RepoWinPE --dir $temp --pattern 'BB-Live.*'
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "WinPE $Versao não baixado: confira se o Release existe em $RepoWinPE e se 'gh auth login' tem acesso a ele."
    }
} else { Write-Warning 'Nenhum Release de versão vX.Y.Z encontrado.' }
if ($terceiros) {
    Write-Host "Baixando ISOs de terceiros ($terceiros)..."
    gh release download $terceiros --repo $Repo --dir $temp
} else { Write-Warning 'Nenhum Release isos-vX.Y.Z encontrado. Rode o workflow "Espelhar ISOs de terceiros".' }

# Remonta o WinPE dividido
$parte1 = Join-Path $temp 'BB-Live.iso.7z.001'
if (Test-Path $parte1) {
    $sevenZip = @("$env:ProgramFiles\7-Zip\7z.exe", "${env:ProgramFiles(x86)}\7-Zip\7z.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $sevenZip) { throw 'O WinPE veio em partes: instale o 7-Zip.' }
    & $sevenZip x $parte1 "-o$temp" -y | Out-Null
    Remove-Item (Join-Path $temp 'BB-Live.iso.7z.*')
}

# Confere hashes (arquivos *.sha256 e SHA256SUMS)
$esperado = @{}
Get-ChildItem $temp -Include '*.sha256', 'SHA256SUMS' -Recurse | ForEach-Object {
    Get-Content $_ | Where-Object { $_ -match '^([0-9a-f]{64})\s+\*?(.+)$' } | ForEach-Object { $esperado[$Matches[2].Trim()] = $Matches[1] }
}
$erros = 0
foreach ($iso in Get-ChildItem $temp -Filter *.iso) {
    $h = (Get-FileHash $iso.FullName -Algorithm SHA256).Hash.ToLower()
    if (-not $esperado.ContainsKey($iso.Name)) {
        Write-Warning "SEM HASH PUBLICADO: $($iso.Name)"; $erros++; continue
    }
    if ($esperado[$iso.Name] -ne $h) {
        Write-Warning "HASH NÃO CONFERE: $($iso.Name)"; $erros++; continue
    }
    Move-Item $iso.FullName (Join-Path $Destino $iso.Name) -Force
    Write-Host "OK  $($iso.Name)" -ForegroundColor Green
}
Remove-Item $temp -Recurse -Force
if ($erros) { throw "$erros ISO(s) sem hash ou com hash diferente: não foram copiadas." }
Write-Host "`nISOs prontas em $Destino. Lembre de copiar ventoy\ventoy\ para \ventoy\ no pendrive."
