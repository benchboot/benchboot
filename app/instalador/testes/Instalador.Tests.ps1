#Requires -Version 7.4
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.5.0' }
<#
  Testes do instalador do BB Maker (Pester 5). Rodam no Windows, contra o setup.exe compilado.

  Variáveis de ambiente:
    BB_SETUP           setup.exe a testar (obrigatória)
    BB_VERSAO          versão do BB_SETUP (obrigatória)
    BB_SETUP_ANTERIOR  setup.exe de uma versão anterior, para o teste de atualização (opcional)
    BB_VERSAO_ANTERIOR versão do BB_SETUP_ANTERIOR
    BB_PASTA_APP       pasta do app publicado, para conferir o hash do que foi instalado (opcional)
    BB_MODO            'usuario' (padrão, sem administrador) ou 'todos' (exige administrador)
    BB_LOGS            pasta dos logs do instalador e do desinstalador (padrão: TEMP)
    BB_ABRIR           '1' para abrir o app instalado e exigir que fique aberto (precisa de área de trabalho)

  Cada bloco instala, confere e desinstala, e deixa a máquina como encontrou.
#>

BeforeDiscovery {
    $script:modo = if ($env:BB_MODO) { $env:BB_MODO } else { 'usuario' }
    $script:temAnterior = [bool]$env:BB_SETUP_ANTERIOR
    $script:abrir = $env:BB_ABRIR -eq '1'
}

BeforeAll {
    $script:AppId = '{AE7231C5-DD0D-49F3-A715-0D043B192084}_is1'
    $script:Modo = if ($env:BB_MODO) { $env:BB_MODO } else { 'usuario' }
    $script:Setup = $env:BB_SETUP
    if (-not $Setup -or -not (Test-Path $Setup)) { throw "BB_SETUP não aponta para um setup.exe: '$Setup'." }

    $script:EhAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)

    if ($Modo -eq 'todos') {
        $script:Pasta = Join-Path $env:ProgramFiles 'BB Maker'
        $script:ChaveArp = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
        $script:ChaveArpOutra = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
        $script:Atalho = Join-Path ([Environment]::GetFolderPath('CommonPrograms', 'DoNotVerify')) 'BB Maker.lnk'
        $script:AtalhoMesa = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory', 'DoNotVerify')) 'BB Maker.lnk'
        $script:ParametroModo = '/ALLUSERS'
    }
    else {
        $script:Pasta = Join-Path $env:LOCALAPPDATA 'Programs\BB Maker'
        $script:ChaveArp = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
        $script:ChaveArpOutra = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppId"
        $script:Atalho = Join-Path ([Environment]::GetFolderPath('Programs', 'DoNotVerify')) 'BB Maker.lnk'
        $script:AtalhoMesa = Join-Path $env:USERPROFILE 'Desktop\BB Maker.lnk'
        $script:ParametroModo = '/CURRENTUSER'
    }
    $script:Dados = Join-Path $env:LOCALAPPDATA 'BenchBoot'
    $script:Logs = if ($env:BB_LOGS) { $env:BB_LOGS } else { $env:TEMP }

    function Invoke-Programa([string] $Exe, [string[]] $Argumentos, [string] $Nome) {
        $log = Join-Path $Logs "$Nome.log"
        $processo = Start-Process $Exe -ArgumentList ($Argumentos + "/LOG=`"$log`"") -Wait -PassThru
        if ($processo.ExitCode -ne 0) {
            if (Test-Path $log) { Get-Content $log | Write-Host }
            throw "$Nome terminou com código $($processo.ExitCode)."
        }
    }

    function Install-BBMaker([string] $Exe, [string[]] $Extras = @()) {
        Invoke-Programa $Exe (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', $ParametroModo) + $Extras) "instalar-$Modo"
    }

    function Uninstall-BBMaker {
        $desinstalador = (Get-ItemProperty $ChaveArp).QuietUninstallString
        # QuietUninstallString vem como: "C:\...\unins000.exe" /SILENT
        if ($desinstalador -notmatch '^"(?<exe>[^"]+)"') { throw "QuietUninstallString inesperado: $desinstalador" }
        Invoke-Programa $Matches.exe @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') "desinstalar-$Modo"
        # O desinstalador termina a remoção numa cópia temporária; espera ela sair.
        $limite = (Get-Date).AddSeconds(30)
        while ((Test-Path $Pasta) -and (Get-Date) -lt $limite) { Start-Sleep -Milliseconds 500 }
    }

    # Mostra onde as coisas foram parar, para entender uma falha sem baixar o artefato.
    function Write-Diagnostico {
        Write-Host "Conta: $([Security.Principal.WindowsIdentity]::GetCurrent().Name); admin: $EhAdmin"
        Write-Host "USERPROFILE=$env:USERPROFILE LOCALAPPDATA=$env:LOCALAPPDATA APPDATA=$env:APPDATA"
        Write-Host "Programs=$([Environment]::GetFolderPath('Programs', 'DoNotVerify')) Desktop=$([Environment]::GetFolderPath('DesktopDirectory', 'DoNotVerify'))"
        Write-Host "Pasta esperada: $Pasta (existe: $(Test-Path $Pasta)); atalho: $Atalho (existe: $(Test-Path $Atalho))"
        Write-Host "Atalho na área de trabalho esperado em: $AtalhoMesa"
        foreach ($raiz in 'HKCU:\Software', 'HKLM:\Software', 'HKLM:\Software\WOW6432Node') {
            Get-ChildItem "$raiz\Microsoft\Windows\CurrentVersion\Uninstall" -ErrorAction SilentlyContinue |
                Where-Object { $_.PSChildName -like '*AE7231C5*' } | ForEach-Object { Write-Host "Registro: $($_.Name)" }
        }
        $log = Join-Path $Logs "instalar-$Modo.log"
        if (Test-Path $log) { Get-Content $log | Select-String -Pattern 'registry|Registry|uninstall|Uninstall|Creating shortcut|Directory for uninstall|admin|Admin' | Select-Object -Last 40 | ForEach-Object { Write-Host "log: $_" } }
    }

    $script:Versao = $env:BB_VERSAO
    if (-not $Versao) { throw 'BB_VERSAO é obrigatória.' }
}

Describe 'Instalador do BB Maker (modo <_>)' -ForEach @($modo) {
    BeforeAll {
        if ($Modo -eq 'todos' -and -not $EhAdmin) { throw 'O modo todos precisa de administrador.' }
        if ($Modo -eq 'usuario' -and $EhAdmin -and -not $env:BB_PERMITIR_ADMIN) {
            throw 'O modo usuario tem que rodar numa conta sem administrador (ou com BB_PERMITIR_ADMIN=1 para abrir o app).'
        }
        if (Test-Path $ChaveArp) { throw "Já existe um BB Maker instalado ($ChaveArp). Desinstale antes do teste." }
        Install-BBMaker $Setup
        Write-Diagnostico
    }

    AfterAll {
        if (Test-Path $ChaveArp) { Uninstall-BBMaker }
    }

    It 'instala o app e o Ventoy na pasta do modo escolhido' {
        Join-Path $Pasta 'BenchBoot.exe' | Should -Exist
        Join-Path $Pasta 'ventoy\Ventoy2Disk.exe' | Should -Exist
        Join-Path $Pasta 'LICENSE' | Should -Exist
        Join-Path $Pasta 'THIRD-PARTY-NOTICES.md' | Should -Exist
    }

    It 'não grava nada fora do escopo do modo' {
        $ChaveArpOutra | Should -Not -Exist
        if ($Modo -eq 'usuario') { Join-Path $env:ProgramFiles 'BB Maker' | Should -Not -Exist }
    }

    It 'cria o atalho do Menu Iniciar apontando para o app instalado' {
        $Atalho | Should -Exist
        $alvo = (New-Object -ComObject WScript.Shell).CreateShortcut($Atalho).TargetPath
        $alvo | Should -Be (Join-Path $Pasta 'BenchBoot.exe')
    }

    It 'não cria atalho na área de trabalho sem pedir' {
        $AtalhoMesa | Should -Not -Exist
    }

    It 'registra o desinstalador em Aplicativos instalados' {
        $chave = Get-ItemProperty $ChaveArp
        $chave.DisplayName | Should -Be 'BB Maker'
        $chave.Publisher | Should -Be 'Fabrintek'
        $chave.DisplayVersion | Should -Be $Versao
        $chave.QuietUninstallString | Should -Not -BeNullOrEmpty
        $chave.InstallLocation.TrimEnd('\') | Should -Be $Pasta
    }

    It 'grava os arquivos do app com o mesmo hash do pacote publicado' -Skip:(-not $env:BB_PASTA_APP) {
        $esperado = (Get-FileHash (Join-Path $env:BB_PASTA_APP 'BenchBoot.exe')).Hash
        (Get-FileHash (Join-Path $Pasta 'BenchBoot.exe')).Hash | Should -Be $esperado
    }

    It 'abre o app instalado e ele fica aberto por 15 s' -Skip:(-not $abrir) {
        $inicio = Get-Date
        $processo = Start-Process (Join-Path $Pasta 'BenchBoot.exe') -PassThru
        Start-Sleep -Seconds 15
        $vivo = -not $processo.HasExited
        if ($vivo) { Stop-Process -Id $processo.Id -Force; $processo.WaitForExit() }
        $erros = Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = $inicio } -ErrorAction SilentlyContinue |
            Where-Object { $_.ProviderName -in '.NET Runtime', 'Application Error' }
        $erros | ForEach-Object { Write-Host $_.Message }
        $vivo | Should -BeTrue
        $erros | Should -BeNullOrEmpty
    }

    It 'cria o atalho na área de trabalho quando pedido, e a reinstalação mantém um só registro' {
        Install-BBMaker $Setup @('/ATALHO=1')
        Get-ChildItem 'C:\Users\*\Desktop\BB Maker.lnk', 'C:\Users\Public\Desktop\BB Maker.lnk' -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Host "Atalho encontrado: $($_.FullName)" }
        $AtalhoMesa | Should -Exist
        @(Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall' -ErrorAction SilentlyContinue |
            Where-Object { (Get-ItemProperty $_.PSPath).DisplayName -eq 'BB Maker' }).Count | Should -Be 1
    }

    It 'desinstala sem deixar pasta, atalhos nem registro, e mantém os dados e as ISOs baixadas' {
        New-Item -ItemType Directory -Force (Join-Path $Dados 'Cache') | Out-Null
        $marca = Join-Path $Dados 'teste-instalador.txt'
        $iso = Join-Path $Dados 'Cache\teste-instalador.iso'
        Set-Content $marca 'fica'
        Set-Content $iso 'fica'
        try {
            Uninstall-BBMaker
            $Pasta | Should -Not -Exist
            $Atalho | Should -Not -Exist
            $AtalhoMesa | Should -Not -Exist
            $ChaveArp | Should -Not -Exist
            $marca | Should -Exist
            $iso | Should -Exist
        }
        finally { Remove-Item $marca, $iso -ErrorAction SilentlyContinue }
    }
}

Describe 'Atualização por cima (modo <_>)' -ForEach @($modo) -Skip:(-not $temAnterior) {
    BeforeAll {
        if (Test-Path $ChaveArp) { throw "Já existe um BB Maker instalado ($ChaveArp)." }
        Install-BBMaker $env:BB_SETUP_ANTERIOR
    }

    AfterAll {
        if (Test-Path $ChaveArp) { Uninstall-BBMaker }
    }

    It 'a versão nova vai para a mesma pasta, troca a versão registrada e mantém as ISOs baixadas' {
        New-Item -ItemType Directory -Force (Join-Path $Dados 'Cache') | Out-Null
        $iso = Join-Path $Dados 'Cache\teste-atualizacao.iso'
        Set-Content $iso 'fica'
        try {
            (Get-ItemProperty $ChaveArp).DisplayVersion | Should -Be $env:BB_VERSAO_ANTERIOR
            Install-BBMaker $Setup
            (Get-ItemProperty $ChaveArp).DisplayVersion | Should -Be $Versao
            (Get-ItemProperty $ChaveArp).InstallLocation.TrimEnd('\') | Should -Be $Pasta
            $ChaveArpOutra | Should -Not -Exist
            $iso | Should -Exist
        }
        finally { Remove-Item $iso -ErrorAction SilentlyContinue }
    }

    It 'lembra a escolha do atalho na área de trabalho na próxima atualização' {
        Install-BBMaker $Setup @('/ATALHO=1')
        (Get-ItemProperty $ChaveArp).'Inno Setup CodeFile: AtalhoNaMesa' | Should -Be '1'
        Remove-Item $AtalhoMesa
        Install-BBMaker $Setup
        (Get-ItemProperty $ChaveArp).'Inno Setup CodeFile: AtalhoNaMesa' | Should -Be '1'
        $AtalhoMesa | Should -Exist
    }
}
