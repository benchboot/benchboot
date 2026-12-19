#Requires -Version 7.4
<#
  Roda Instalador.Tests.ps1 e falha (código 1) se algum teste falhar ou não rodar.
  Usado pelo CI, direto ou dentro de uma conta local sem administrador.
#>
param(
    [Parameter(Mandatory)] [string] $Resultado
)
$ErrorActionPreference = 'Stop'
Import-Module Pester -MinimumVersion 5.5.0
$config = New-PesterConfiguration
$config.Run.Path = Join-Path $PSScriptRoot 'Instalador.Tests.ps1'
$config.Run.Exit = $false
$config.Run.PassThru = $true
$config.Output.Verbosity = 'Detailed'
$config.TestResult.Enabled = $true
$config.TestResult.OutputFormat = 'JUnitXml'
$config.TestResult.OutputPath = $Resultado
$r = Invoke-Pester -Configuration $config
if ($r.FailedCount -gt 0 -or $r.FailedBlocksCount -gt 0 -or $r.PassedCount -eq 0) { exit 1 }
exit 0
