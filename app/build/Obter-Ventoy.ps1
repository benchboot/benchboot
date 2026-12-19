#Requires -Version 7.4
<#
  Baixa o Ventoy fixado em ventoy.json, confere o SHA-256 do zip e extrai.
  Devolve a pasta extraída, a versão e o SHA-256 do Ventoy2Disk.exe (que vai embutido no app).
#>
param(
    [Parameter(Mandatory)] [string] $Destino
)
$ErrorActionPreference = 'Stop'
$v = Get-Content (Join-Path $PSScriptRoot 'ventoy.json') -Raw | ConvertFrom-Json
$zip = Join-Path ([IO.Path]::GetTempPath()) $v.arquivo
Invoke-WebRequest -Uri $v.endereco -OutFile $zip
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $v.sha256) { throw "SHA-256 do $($v.arquivo) não confere: $hash (esperado $($v.sha256))." }
Expand-Archive $zip -DestinationPath $Destino -Force
$pasta = Join-Path $Destino $v.pasta
$exe = (Get-FileHash (Join-Path $pasta 'Ventoy2Disk.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "Ventoy $($v.versao) conferido; Ventoy2Disk.exe = $exe"
[pscustomobject]@{ Pasta = $pasta; Versao = $v.versao; Sha256Exe = $exe; CodigoFonte = $v.codigoFonte }
