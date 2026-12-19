#Requires -Version 7.4
<#
  Acrescenta ao SBOM CycloneDX do app o que vai junto no pacote e o .NET não enxerga:
  o Ventoy (pasta ventoy\, sem modificação) e o runtime do instalador Inno Setup.
#>
param(
    [Parameter(Mandatory)] [string] $Sbom
)
$ErrorActionPreference = 'Stop'
$ventoy = Get-Content (Join-Path $PSScriptRoot 'ventoy.json') -Raw | ConvertFrom-Json
$inno = Get-Content (Join-Path $PSScriptRoot 'inno.json') -Raw | ConvertFrom-Json
$documento = Get-Content $Sbom -Raw | ConvertFrom-Json -Depth 64
if (-not $documento.components) { $documento | Add-Member components @() }

$documento.components += [pscustomobject]@{
    type = 'application'; 'bom-ref' = "ventoy@$($ventoy.versao)"; name = 'Ventoy'; version = $ventoy.versao
    licenses = @(@{ license = @{ id = 'GPL-3.0-or-later' } })
    purl = "pkg:github/ventoy/Ventoy@v$($ventoy.versao)"
    hashes = @(@{ alg = 'SHA-256'; content = $ventoy.sha256 })
    externalReferences = @(@{ type = 'source-distribution'; url = $ventoy.codigoFonte })
}
$documento.components += [pscustomobject]@{
    type = 'application'; 'bom-ref' = "innosetup@$($inno.versao)"; name = 'Inno Setup (runtime do instalador)'; version = $inno.versao
    licenses = @(@{ license = @{ name = 'Inno Setup License'; url = $inno.licenca } })
    hashes = @(@{ alg = 'SHA-256'; content = $inno.sha256 })
    externalReferences = @(@{ type = 'distribution'; url = $inno.endereco })
}
$documento | ConvertTo-Json -Depth 64 | Set-Content $Sbom -Encoding utf8
Write-Host "SBOM completado com Ventoy $($ventoy.versao) e Inno Setup $($inno.versao)."
