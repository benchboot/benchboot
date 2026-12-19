#Requires -Version 7.4
<#
  Publica o BB Maker (win-x64, pasta autocontida) e monta a pasta que vai no zip e no instalador:
  app + ventoy\ (sem modificação) + LICENSE + THIRD-PARTY-NOTICES.md.
  Sem arquivo único: o WPF não carrega o DirectWriteForwarder.dll de dentro do bundle, e extrair
  DLLs para o Temp do usuário a cada execução abriria espaço para trocá-las.
#>
param(
    [Parameter(Mandatory)] [string] $Versao,
    [Parameter(Mandatory)] [string] $Saida,
    [Parameter(Mandatory)] [string] $PastaVentoy,
    [Parameter(Mandatory)] [string] $Sha256Ventoy
)
$ErrorActionPreference = 'Stop'
$app = Split-Path $PSScriptRoot -Parent
$raiz = Split-Path $app -Parent
$projeto = Join-Path $app 'src/BenchBoot.App/BenchBoot.App.csproj'

# Restore separado, travado no lock file (que já tem a seção win-x64), e publish sem restore.
dotnet restore $projeto -r win-x64 --locked-mode | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet restore falhou.' }
dotnet publish $projeto -c Release -r win-x64 --self-contained --no-restore `
    -p:DebugType=embedded "-p:Version=$Versao" "-p:Sha256DoVentoy=$Sha256Ventoy" -o $Saida | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falhou.' }

Copy-Item $PastaVentoy (Join-Path $Saida 'ventoy') -Recurse
Copy-Item (Join-Path $raiz 'LICENSE'), (Join-Path $raiz 'THIRD-PARTY-NOTICES.md') $Saida
Write-Host "BB Maker $Versao publicado em $Saida."
