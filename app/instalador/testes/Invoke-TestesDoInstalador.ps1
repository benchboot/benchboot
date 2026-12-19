#Requires -Version 7.4
<#
  Roda Instalador.Tests.ps1 e sai com código 1 se algum teste falhar ou nenhum rodar.
  Recebe tudo por parâmetro porque o CI também o chama numa conta sem administrador, criada
  com Start-Process -Credential, que não herda as variáveis de ambiente de quem chamou.
#>
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $Versao,
    [Parameter(Mandatory)] [string] $Resultado,
    [ValidateSet('usuario', 'todos')] [string] $Modo = 'usuario',
    [string] $SetupAnterior,
    [string] $VersaoAnterior,
    [string] $PastaApp,
    [string] $Logs,
    [switch] $Abrir,
    [switch] $PermitirAdmin
)
$ErrorActionPreference = 'Stop'

# Start-Process -Credential repassa as variáveis de ambiente de quem chamou (o runneradmin).
# Refaz as pastas do perfil a partir da conta que está rodando de fato, senão TEMP e
# LOCALAPPDATA apontam para o perfil do administrador, onde esta conta não pode gravar.
# O perfil vem do registro (ProfileList), pelo SID da conta: as pastas conhecidas do Windows
# são expandidas a partir de %USERPROFILE%, que também chegou errado.
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$env:USERPROFILE = (Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$sid").ProfileImagePath
$env:HOMEDRIVE = Split-Path $env:USERPROFILE -Qualifier
$env:HOMEPATH = Split-Path $env:USERPROFILE -NoQualifier
$env:LOCALAPPDATA = Join-Path $env:USERPROFILE 'AppData\Local'
$env:APPDATA = Join-Path $env:USERPROFILE 'AppData\Roaming'
$env:TEMP = Join-Path $env:LOCALAPPDATA 'Temp'
$env:TMP = $env:TEMP
New-Item -ItemType Directory -Force $env:TEMP | Out-Null
Write-Host "Testes como $([Security.Principal.WindowsIdentity]::GetCurrent().Name), perfil $env:USERPROFILE."

$env:BB_SETUP = $Setup
$env:BB_VERSAO = $Versao
$env:BB_MODO = $Modo
$env:BB_SETUP_ANTERIOR = $SetupAnterior
$env:BB_VERSAO_ANTERIOR = $VersaoAnterior
$env:BB_PASTA_APP = $PastaApp
$env:BB_LOGS = if ($Logs) { $Logs } else { $env:TEMP }
$env:BB_ABRIR = if ($Abrir) { '1' } else { '' }
$env:BB_PERMITIR_ADMIN = if ($PermitirAdmin) { '1' } else { '' }

Import-Module Pester -MinimumVersion 5.5.0
$config = New-PesterConfiguration
$config.Run.Path = Join-Path $PSScriptRoot 'Instalador.Tests.ps1'
$config.Run.PassThru = $true
$config.Output.Verbosity = 'Detailed'
$config.TestResult.Enabled = $true
$config.TestResult.OutputFormat = 'JUnitXml'
$config.TestResult.OutputPath = $Resultado
$r = Invoke-Pester -Configuration $config
if ($r.FailedCount -gt 0 -or $r.FailedBlocksCount -gt 0 -or $r.FailedContainersCount -gt 0 -or $r.PassedCount -eq 0) { exit 1 }
exit 0
