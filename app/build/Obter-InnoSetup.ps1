#Requires -Version 7.4
<#
  Baixa o Inno Setup fixado em inno.json, confere o SHA-256 e a assinatura Authenticode do
  autor, e instala em modo portátil, sem administrador, numa pasta de trabalho.
  Devolve o caminho do ISCC.exe.
#>
param(
    [Parameter(Mandatory)] [string] $Destino
)
$ErrorActionPreference = 'Stop'
$inno = Get-Content (Join-Path $PSScriptRoot 'inno.json') -Raw | ConvertFrom-Json
if ($inno.sha256 -notmatch '^[0-9a-f]{64}$') { throw "inno.json sem SHA-256 válido: '$($inno.sha256)'." }

$baixado = Join-Path ([IO.Path]::GetTempPath()) $inno.arquivo
Invoke-WebRequest -Uri $inno.endereco -OutFile $baixado
$hash = (Get-FileHash $baixado -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne $inno.sha256) { throw "SHA-256 do $($inno.arquivo) não confere: $hash (esperado $($inno.sha256))." }
$assinatura = Get-AuthenticodeSignature $baixado
if ($assinatura.Status -ne 'Valid' -or $assinatura.SignerCertificate.Subject -notmatch [regex]::Escape($inno.assinante)) {
    throw "Assinatura do $($inno.arquivo) inválida ou de outro autor: $($assinatura.Status), $($assinatura.SignerCertificate.Subject)."
}

$processo = Start-Process $baixado -Wait -PassThru -ArgumentList @(
    '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', '/PORTABLE=1', "/DIR=`"$Destino`"")
if ($processo.ExitCode -ne 0) { throw "Instalação do Inno Setup falhou (código $($processo.ExitCode))." }
$iscc = Join-Path $Destino 'ISCC.exe'
if (-not (Test-Path $iscc)) { throw "ISCC.exe não encontrado em $Destino." }
Write-Host "Inno Setup $($inno.versao) conferido e pronto em $Destino."
$iscc
