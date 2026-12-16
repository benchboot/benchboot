#Requires -Version 5.1
#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Prepara o ambiente de build do BB Live (PhoenixPE + PEBakery).

.DESCRIPTION
    1. Baixa a versão fixada do PhoenixPE (que já traz o PEBakery) para a pasta de trabalho.
    2. Copia o conteúdo de uma ISO oficial do Windows 11 x64 para servir de fonte.
    3. Instala os scripts PEBakery da BenchBoot em Projects\MyApps\BenchBoot.
    4. Copia os drivers de fabricantes (vídeo, rede, armazenamento) para o Workbench do PhoenixPE.
    5. Abre o PEBakery. A seleção de scripts está em winpe\perfil-build.md.

    Nenhum binário de terceiros é guardado no repositório: tudo é baixado da fonte oficial.

.PARAMETER WindowsIso
    Caminho da ISO oficial do Windows 11 x64 (https://www.microsoft.com/software-download/windows11).

.PARAMETER WorkDir
    Pasta de trabalho do build. Precisa de ~30 GB livres. Evite caminhos com espaços.

.PARAMETER PhoenixPETag
    Versão (tag) do PhoenixPE a usar. Fixada para builds reproduzíveis.

.EXAMPLE
    .\build.ps1 -WindowsIso D:\ISOs\Win11_24H2_BrazilianPortuguese_x64.iso
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateScript({ Test-Path $_ -PathType Leaf })]
    [string]$WindowsIso,

    [string]$WorkDir = 'C:\BenchBootBuild',

    [string]$PhoenixPETag = '2026.10.25',

    [switch]$SkipLaunch
)

$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'   # acelera Invoke-WebRequest

$RepoWinPE   = $PSScriptRoot
$PhoenixDir  = Join-Path $WorkDir 'PhoenixPE'
$SourceDir   = Join-Path $WorkDir 'Source\Win11_x64'
$DownloadDir = Join-Path $WorkDir 'Downloads'

function Write-Step([string]$Text) { Write-Host "`n==> $Text" -ForegroundColor Cyan }

if (-not [Environment]::Is64BitOperatingSystem) { throw 'O build precisa de um Windows 64 bits.' }
if ($WorkDir -match '\s') { throw "WorkDir não pode ter espaços: '$WorkDir'" }

New-Item -ItemType Directory -Force -Path $WorkDir, $DownloadDir | Out-Null

# ---------------------------------------------------------------------------
Write-Step "Baixando PhoenixPE $PhoenixPETag"
if (-not (Test-Path (Join-Path $PhoenixDir 'PEBakery.exe'))) {
    $release = Invoke-RestMethod -UseBasicParsing `
        -Uri "https://api.github.com/repos/PhoenixPE/PhoenixPE/releases/tags/$PhoenixPETag" `
        -Headers @{ 'User-Agent' = 'benchboot-build' }

    $asset = $release.assets | Where-Object { $_.name -match '\.(zip|7z)$' } | Select-Object -First 1
    if (-not $asset) { throw "Nenhum pacote .zip/.7z encontrado no release $PhoenixPETag do PhoenixPE." }

    $archive = Join-Path $DownloadDir $asset.name
    Invoke-WebRequest -UseBasicParsing -Uri $asset.browser_download_url -OutFile $archive

    $extractTo = Join-Path $WorkDir '_phoenix_extract'
    Remove-Item $extractTo -Recurse -Force -ErrorAction SilentlyContinue
    if ($archive -like '*.zip') {
        Expand-Archive -Path $archive -DestinationPath $extractTo -Force
    } else {
        $sevenZip = @("$env:ProgramFiles\7-Zip\7z.exe", "${env:ProgramFiles(x86)}\7-Zip\7z.exe") |
            Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $sevenZip) { throw 'O pacote do PhoenixPE é .7z: instale o 7-Zip (https://www.7-zip.org) e rode de novo.' }
        & $sevenZip x $archive "-o$extractTo" -y | Out-Null
    }

    # O pacote pode vir com uma pasta raiz: localiza a que contém o PEBakery.exe
    $pebakery = Get-ChildItem $extractTo -Recurse -Filter 'PEBakery.exe' | Select-Object -First 1
    if (-not $pebakery) { throw 'PEBakery.exe não encontrado no pacote do PhoenixPE.' }
    Remove-Item $PhoenixDir -Recurse -Force -ErrorAction SilentlyContinue
    Move-Item $pebakery.DirectoryName $PhoenixDir
    Remove-Item $extractTo -Recurse -Force -ErrorAction SilentlyContinue
} else {
    Write-Host 'PhoenixPE já presente, mantendo.'
}

# ---------------------------------------------------------------------------
Write-Step 'Copiando fonte do Windows 11 a partir da ISO'
if (-not (Test-Path (Join-Path $SourceDir 'sources\install.wim')) -and
    -not (Test-Path (Join-Path $SourceDir 'sources\install.esd'))) {
    $mount = Mount-DiskImage -ImagePath (Resolve-Path $WindowsIso) -PassThru
    try {
        $letter = ($mount | Get-Volume).DriveLetter
        New-Item -ItemType Directory -Force -Path $SourceDir | Out-Null
        robocopy "$($letter):\" $SourceDir /E /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy falhou com código $LASTEXITCODE" }
    } finally {
        Dismount-DiskImage -ImagePath (Resolve-Path $WindowsIso) | Out-Null
    }
} else {
    Write-Host 'Fonte do Windows já presente, mantendo.'
}

# ---------------------------------------------------------------------------
Write-Step 'Instalando scripts BenchBoot no PhoenixPE'
$myApps = Join-Path $PhoenixDir 'Projects\MyApps\BenchBoot'
Remove-Item $myApps -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $myApps | Out-Null
Copy-Item (Join-Path $RepoWinPE 'benchboot\scripts\*') $myApps -Recurse -Force
Write-Host "Scripts copiados para $myApps"

# ---------------------------------------------------------------------------
Write-Step 'Copiando drivers para o Workbench'
$driverTarget = Join-Path $PhoenixDir 'Workbench\Drivers\x64'
$driverSource = Join-Path $RepoWinPE 'drivers\x64'
New-Item -ItemType Directory -Force -Path $driverTarget | Out-Null
if (Test-Path $driverSource) {
    robocopy $driverSource $driverTarget /E /NFL /NDL /NJH /NJS /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy falhou com código $LASTEXITCODE" }
    $infCount = (Get-ChildItem $driverTarget -Recurse -Filter *.inf).Count
    Write-Host "$infCount arquivos .inf no Workbench."
} else {
    Write-Warning "Nenhum driver em $driverSource. Sem eles, GPU NVIDIA/AMD roda só com o driver básico (sem 3D). Veja winpe\drivers\README.md."
}

# ---------------------------------------------------------------------------
Write-Step 'Pronto para o build'
Write-Host @"
No PEBakery:
  1. Projeto PhoenixPE > Source Directory: $SourceDir
  2. Marque/desmarque os scripts conforme winpe\perfil-build.md
  3. Clique em Build. A ISO sai em $PhoenixDir\ISO (ou conforme Media Creation)
"@

if (-not $SkipLaunch) {
    Start-Process -FilePath (Join-Path $PhoenixDir 'PEBakery.exe') -WorkingDirectory $PhoenixDir
}
