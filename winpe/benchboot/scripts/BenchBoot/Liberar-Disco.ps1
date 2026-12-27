<#
.SYNOPSIS
    Libera um disco interno escolhido pelo técnico, com confirmação. Os outros seguem protegidos.
#>
[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'Discos.ps1')
$textos = Get-TextosDosDiscos

$protegidos = @(Get-DiscosProtegidos)
if ($protegidos.Count -eq 0) { Write-Host $textos.NadaParaLiberar; return }

Write-Host "`n$($textos.ExplicaLiberar)`n" -ForegroundColor Yellow
foreach ($d in $protegidos) { Write-Host "  $($d.Number)  $("$($d.FriendlyName)".Trim())  $([math]::Round($d.Size / 1GB)) GB" }

$numero = ConvertTo-NumeroDeDisco -Texto (Read-Host "`n$($textos.QualDisco)") -Validos $protegidos.Number
if ($null -eq $numero) { Write-Host $textos.Cancelado; return }

$disco = $protegidos | Where-Object Number -EQ $numero
$pergunta = $textos.Confirme -f $numero, "$($disco.FriendlyName)".Trim(), [math]::Round($disco.Size / 1GB)
if ((Read-Host $pergunta).Trim() -ne $textos.PalavraLiberar) { Write-Host $textos.Cancelado; return }

Unlock-DiscoInterno -Numero $numero
Write-Host ($textos.Liberado -f $numero) -ForegroundColor Green
