<#
.SYNOPSIS
    Publica a ISO do BB Live (gerada no PEBakery) no Release de uma versão no GitHub.

.DESCRIPTION
    Requer o GitHub CLI (https://cli.github.com) autenticado com acesso de escrita ao
    repositório privado benchboot/bb-live. A ISO do WinPE nunca vai para o
    repositório público: ela contém arquivos da mídia do Windows, drivers e freewares que
    não podem ser redistribuídos publicamente.
    O GitHub aceita até 2 GiB por arquivo em Release: se a ISO passar disso, ela é
    dividida em partes de 1,9 GB com 7-Zip (sem compressão) e o tools\baixar-isos.ps1
    remonta na hora de baixar.

.EXAMPLE
    .\tools\publicar-winpe.ps1 -Iso C:\BenchBootBuild\PhoenixPE\ISO\PhoenixPE.iso -Versao v0.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateScript({ Test-Path $_ -PathType Leaf })][string]$Iso,
    [Parameter(Mandatory)][ValidatePattern('^v\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')][string]$Versao,
    [string]$Repo = 'benchboot/bb-live'
)
$ErrorActionPreference = 'Stop'
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Instale o GitHub CLI: winget install GitHub.cli' }

$temp = Join-Path $env:TEMP "winpe-release-$Versao"
Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $temp | Out-Null

$destino = Join-Path $temp 'BB-Live.iso'
Copy-Item $Iso $destino
$hash = (Get-FileHash $destino -Algorithm SHA256).Hash.ToLower()
"$hash  BB-Live.iso" | Set-Content (Join-Path $temp 'BB-Live.iso.sha256') -Encoding ascii

$arquivos = @()
if ((Get-Item $destino).Length -gt 2GB - 1MB) {
    $sevenZip = @("$env:ProgramFiles\7-Zip\7z.exe", "${env:ProgramFiles(x86)}\7-Zip\7z.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $sevenZip) { throw 'A ISO passa de 2 GB: instale o 7-Zip para dividir.' }
    Write-Host 'ISO maior que 2 GB: dividindo em partes de 1,9 GB...'
    & $sevenZip a -t7z -mx0 -v1900m (Join-Path $temp 'BB-Live.iso.7z') $destino | Out-Null
    $arquivos += Get-ChildItem $temp -Filter 'BB-Live.iso.7z.*' | ForEach-Object FullName
} else {
    $arquivos += $destino
}
$arquivos += Join-Path $temp 'BB-Live.iso.sha256'

gh release view $Versao --repo $Repo *> $null
if ($LASTEXITCODE -ne 0) {
    $pre = if ($Versao -match '-') { '--prerelease' } else { $null }
    gh release create $Versao --repo $Repo $pre --title "BenchBoot $Versao" --notes "Versão $Versao do pendrive BenchBoot."
}
gh release upload $Versao --repo $Repo --clobber @arquivos
if ($LASTEXITCODE -ne 0) { throw 'Falha no upload para o GitHub.' }

Remove-Item $temp -Recurse -Force
Write-Host "WinPE publicado em https://github.com/$Repo/releases/tag/$Versao (SHA256 $hash)" -ForegroundColor Green
