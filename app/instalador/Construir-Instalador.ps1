#Requires -Version 7.4
<#
  Compila o instalador do BB Maker a partir da pasta do app já publicada (Publicar-App.ps1).
  Devolve o caminho do setup.exe.
#>
param(
    [Parameter(Mandatory)] [string] $Iscc,
    [Parameter(Mandatory)] [string] $Versao,
    [Parameter(Mandatory)] [string] $PastaApp,
    [Parameter(Mandatory)] [string] $Saida
)
$ErrorActionPreference = 'Stop'
$semver = '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$'
if ($Versao -cnotmatch $semver) { throw "'$Versao' não é SemVer." }
$numerica = ($Versao -split '-')[0] + '.0'

foreach ($item in 'BenchBoot.exe', 'ventoy\Ventoy2Disk.exe', 'LICENSE', 'THIRD-PARTY-NOTICES.md') {
    if (-not (Test-Path (Join-Path $PastaApp $item))) { throw "Falta $item em $PastaApp." }
}

New-Item -ItemType Directory -Force $Saida | Out-Null
& $Iscc /Q "/DVersao=$Versao" "/DVersaoNumerica=$numerica" "/DPastaApp=$((Resolve-Path $PastaApp).Path)" `
    "/O$((Resolve-Path $Saida).Path)" (Join-Path $PSScriptRoot 'BBMaker.iss') | Out-Host
if ($LASTEXITCODE -ne 0) { throw "ISCC falhou (código $LASTEXITCODE)." }
$setup = Join-Path $Saida "BB-Maker-$Versao-win-x64-setup.exe"
if (-not (Test-Path $setup)) { throw "Instalador não gerado: $setup." }
$setup
