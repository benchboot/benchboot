<#
.SYNOPSIS
    Baixa a ISO oficial do Windows direto da Microsoft, usando o Fido (GPL-3.0, autor do Rufus).

.DESCRIPTION
    As ISOs do Windows não são guardadas nos Releases deste repositório: os termos da
    Microsoft não permitem redistribuir. Este script pega o link oficial e temporário da
    Microsoft e baixa direto para o pendrive.

.EXAMPLE
    .\tools\baixar-windows.ps1 -Destino E:\ -Windows 11
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Destino,
    [ValidateSet('10', '11')][string]$Windows = '11',
    [string]$Idioma = 'Brazilian Portuguese'
)
$ErrorActionPreference = 'Stop'
$fido = Join-Path $env:TEMP 'Fido.ps1'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/pbatard/Fido/raw/master/Fido.ps1' -OutFile $fido

$url = & powershell -NoProfile -ExecutionPolicy Bypass -File $fido -Win $Windows -Rel Latest -Ed Pro -Lang $Idioma -Arch x64 -GetUrl
$url = ($url | Where-Object { $_ -match '^https://' } | Select-Object -Last 1)
if (-not $url) { throw 'O Fido não retornou um link da Microsoft.' }

$arquivo = Join-Path $Destino "Windows$Windows-x64-PTBR.iso"
Write-Host "Baixando Windows $Windows da Microsoft para $arquivo ..."
Start-BitsTransfer -Source $url -Destination $arquivo
Write-Host 'Concluído.' -ForegroundColor Green
