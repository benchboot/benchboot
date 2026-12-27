#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.5.0' }

BeforeAll {
    $script:pastaScripts = [IO.Path]::Combine($PSScriptRoot, '..', 'benchboot', 'scripts')

    # No CI em Linux não existe o módulo Storage: estas funções só dão um nome para o Mock, com os
    # tipos do módulo de verdade (Get-Disk recebe uma lista; bool não informado vale $false).
    if (-not (Get-Command Get-Disk -ErrorAction SilentlyContinue)) {
        function global:Get-Disk { [CmdletBinding()] param([uint32[]]$Number) }
        function global:Set-Disk { [CmdletBinding()] param([uint32]$Number, [bool]$IsOffline, [bool]$IsReadOnly) }
        function global:Get-Partition { param($DiskNumber) }
        function global:Get-Volume { param([Parameter(ValueFromPipeline)]$Partition) }
    }
    . ([IO.Path]::Combine($pastaScripts, 'BenchBoot', 'Discos.ps1'))

    function New-DiscoDeTeste([int]$Numero, [string]$Barramento, [bool]$Offline = $false, [bool]$SomenteLeitura = $false) {
        [pscustomobject]@{
            Number = $Numero; BusType = $Barramento; FriendlyName = "Disco $Numero"; Size = 256GB
            IsOffline = $Offline; IsReadOnly = $SomenteLeitura
        }
    }
}

Describe 'Test-DiscoProtegivel' {
    It 'protege disco <_>' -ForEach 'SATA', 'NVMe', 'RAID', 'SAS', 'SCSI', 'ATA', 'MMC', 'SD', 'Spaces', 'Unknown', '' {
        Test-DiscoProtegivel (New-DiscoDeTeste 0 $_) | Should -BeTrue
    }
    It 'não mexe em disco <_>' -ForEach 'USB', 'Virtual', 'File Backed Virtual' {
        Test-DiscoProtegivel (New-DiscoDeTeste 0 $_) | Should -BeFalse
    }
}

Describe 'Protect-DiscosInternos' {
    BeforeEach {
        $script:discos = @()
        Mock Get-Disk { if ($PesterBoundParameters.ContainsKey('Number')) { $discos | Where-Object Number -In $Number } else { $discos } }
        Mock Set-Disk {
            $d = $discos | Where-Object Number -EQ $Number
            if ($PesterBoundParameters.ContainsKey('IsOffline')) { $d.IsOffline = $IsOffline }
            if ($PesterBoundParameters.ContainsKey('IsReadOnly')) { $d.IsReadOnly = $IsReadOnly }
        }
    }

    It 'desliga e bloqueia os internos e deixa o USB como está' {
        $script:discos = @((New-DiscoDeTeste 0 'NVMe'), (New-DiscoDeTeste 1 'SATA'), (New-DiscoDeTeste 2 'USB'))
        $r = @(Protect-DiscosInternos)
        $r.Numero | Should -Be 0, 1
        $r.Protegido | Should -Be $true, $true
        $discos[2].IsOffline | Should -BeFalse
        $discos[2].IsReadOnly | Should -BeFalse
    }

    It 'não toca de novo num disco que já está protegido' {
        $script:discos = @(New-DiscoDeTeste 0 'NVMe' $true $true)
        $r = @(Protect-DiscosInternos)
        $r[0].Protegido | Should -BeTrue
        $r[0].EstavaLigado | Should -BeFalse
        Should -Invoke Set-Disk -Times 0
    }

    It 'marca o disco que o Windows Live já tinha ligado, porque ele pode ter sido alterado' {
        $script:discos = @(New-DiscoDeTeste 0 'NVMe')
        @(Protect-DiscosInternos)[0].EstavaLigado | Should -BeTrue
    }

    It 'conta como falha quando o Windows recusa e segue para os outros discos' {
        $script:discos = @((New-DiscoDeTeste 0 'SATA'), (New-DiscoDeTeste 1 'NVMe'))
        Mock Set-Disk { throw 'acesso negado' } -ParameterFilter { $Number -eq 0 }
        $r = @(Protect-DiscosInternos)
        $r[0].Protegido | Should -BeFalse
        $r[0].Erro | Should -BeLike '*acesso negado*'
        $r[1].Protegido | Should -BeTrue
    }

    It 'relê o disco: comando aceito sem efeito também é falha' {
        $script:discos = @(New-DiscoDeTeste 0 'SATA')
        Mock Set-Disk { }
        @(Protect-DiscosInternos)[0].Protegido | Should -BeFalse
    }

    It 'não esconde a falha de listar os discos' {
        Mock Get-Disk { throw 'sem o serviço de armazenamento' }
        { Protect-DiscosInternos } | Should -Throw '*armazenamento*'
    }
}

Describe 'Unlock-DiscoInterno' {
    BeforeEach {
        $script:discos = @((New-DiscoDeTeste 0 'NVMe' $true $true), (New-DiscoDeTeste 1 'SATA' $true $true))
        Mock Get-Disk { if ($PesterBoundParameters.ContainsKey('Number')) { $discos | Where-Object Number -In $Number } else { $discos } }
        Mock Set-Disk {
            $d = $discos | Where-Object Number -EQ $Number
            if ($PesterBoundParameters.ContainsKey('IsOffline')) { $d.IsOffline = $IsOffline }
            if ($PesterBoundParameters.ContainsKey('IsReadOnly')) { $d.IsReadOnly = $IsReadOnly }
        }
    }
    It 'libera só o disco escolhido' {
        Unlock-DiscoInterno -Numero 1
        $discos[1].IsOffline | Should -BeFalse
        $discos[1].IsReadOnly | Should -BeFalse
        $discos[0].IsOffline | Should -BeTrue
        $discos[0].IsReadOnly | Should -BeTrue
    }
    It 'recusa um número que não está na lista' {
        { Unlock-DiscoInterno -Numero 7 } | Should -Throw
        Should -Invoke Set-Disk -Times 0
    }
}

Describe 'ConvertTo-NumeroDeDisco' {
    It 'aceita só um número da lista: "<Texto>"' -ForEach @(
        @{ Texto = '1'; Esperado = 1 }, @{ Texto = ' 0 '; Esperado = 0 }
        @{ Texto = ''; Esperado = $null }, @{ Texto = 'x'; Esperado = $null }
        @{ Texto = '5'; Esperado = $null }, @{ Texto = '-1'; Esperado = $null }
        @{ Texto = '99999999999'; Esperado = $null }
    ) {
        ConvertTo-NumeroDeDisco -Texto $Texto -Validos 0, 1 | Should -Be $Esperado
    }
}

Describe 'Get-PastaLaudos' {
    BeforeEach {
        $script:raiz = Join-Path $TestDrive ([guid]::NewGuid())
        $script:pendrive = Join-Path $raiz 'pendrive'
        $script:outroUsb = Join-Path $raiz 'outro'
        $script:memoria = Join-Path $raiz 'memoria'
        New-Item -ItemType Directory -Path $pendrive, $outroUsb, $memoria | Out-Null
        $script:volumes = @(
            [pscustomobject]@{ Disco = 3; Raiz = $outroUsb; Rotulo = 'CLIENTE'; Livre = 9GB; SomenteLeitura = $false }
            [pscustomobject]@{ Disco = 4; Raiz = $pendrive; Rotulo = 'Ventoy'; Livre = 5GB; SomenteLeitura = $false }
        )
        Mock Get-VolumesUsb { $volumes }
    }

    It 'usa o pendrive montado pelo BB Maker, não o primeiro USB que aparecer' {
        Set-Content (Join-Path $pendrive 'benchboot.json') '{}'
        $r = Get-PastaLaudos -Memoria $memoria
        $r.Pasta | Should -Be (Join-Path $pendrive 'Laudos')
        $r.NoPendrive | Should -BeTrue
        Test-Path $r.Pasta | Should -BeTrue
        Test-Path (Join-Path $outroUsb 'Laudos') | Should -BeFalse
    }

    It 'reconhece também o pendrive montado à mão, com a ISO do BB Live' {
        Set-Content (Join-Path $pendrive 'BB-Live.iso') ''
        (Get-PastaLaudos -Memoria $memoria).NoPendrive | Should -BeTrue
    }

    It 'usa outra partição do mesmo pendrive quando a principal não aceita gravação' {
        Set-Content (Join-Path $pendrive 'benchboot.json') '{}'
        $volumes[1].Livre = 0
        $dados = Join-Path $raiz 'dados'
        New-Item -ItemType Directory -Path $dados | Out-Null
        $script:volumes += [pscustomobject]@{ Disco = 4; Raiz = $dados; Rotulo = 'DADOS'; Livre = 1GB; SomenteLeitura = $false }
        (Get-PastaLaudos -Memoria $memoria).Pasta | Should -Be (Join-Path $dados 'Laudos')
    }

    It 'nunca grava na partição de boot do Ventoy' {
        Set-Content (Join-Path $pendrive 'benchboot.json') '{}'
        $volumes[1].Livre = 0
        $efi = Join-Path $raiz 'efi'
        New-Item -ItemType Directory -Path $efi | Out-Null
        $script:volumes += [pscustomobject]@{ Disco = 4; Raiz = $efi; Rotulo = 'VTOYEFI'; Livre = 20MB; SomenteLeitura = $false }
        (Get-PastaLaudos -Memoria $memoria).NoPendrive | Should -BeFalse
    }

    It 'sem o pendrive, guarda na memória e avisa, sem usar outro USB' {
        $r = Get-PastaLaudos -Memoria $memoria
        $r.Pasta | Should -Be (Join-Path $memoria 'Laudos')
        $r.NoPendrive | Should -BeFalse
        Test-Path (Join-Path $outroUsb 'Laudos') | Should -BeFalse
    }

    It 'pendrive travado para gravação: guarda na memória' {
        Set-Content (Join-Path $pendrive 'benchboot.json') '{}'
        $volumes[1].SomenteLeitura = $true
        (Get-PastaLaudos -Memoria $memoria).NoPendrive | Should -BeFalse
    }
}

Describe 'Get-TextosDosDiscos' {
    It '<Cultura> usa <Idioma>' -ForEach @(
        @{ Cultura = 'pt-BR'; Idioma = 'pt' }, @{ Cultura = 'pt-PT'; Idioma = 'pt' }
        @{ Cultura = 'en-US'; Idioma = 'en' }, @{ Cultura = 'de-DE'; Idioma = 'en' }, @{ Cultura = ''; Idioma = 'en' }
    ) {
        (Get-TextosDosDiscos -Cultura $Cultura).Idioma | Should -Be $Idioma
    }
    It 'tem os mesmos textos nos dois idiomas' {
        $pt = Get-TextosDosDiscos -Cultura 'pt-BR'; $en = Get-TextosDosDiscos -Cultura 'en-US'
        ($pt.Keys | Sort-Object) | Should -Be ($en.Keys | Sort-Object)
    }
}

Describe 'Configuração da imagem' {
    BeforeAll { $script:toolkit = Get-Content ([IO.Path]::Combine($pastaScripts, 'BenchBoot-Toolkit.script')) -Raw }

    It 'inicia com os discos internos desligados (política 4)' {
        $toolkit | Should -Match 'RegWrite,HKLM,REG_DWORD,"Tmp_System\\ControlSet001\\Services\\partmgr\\Parameters","SanPolicy",4\r?\n'
    }
    It 'não usa arquivo de paginação' {
        $toolkit | Should -Match '"PagingFiles",""\r?\n'
        $toolkit | Should -Match '"SwapfileControl",0\r?\n'
    }
    It 'protege antes da área de trabalho e confere depois' {
        $toolkit | Should -Match 'AddAutoRun,PreShell,HideWait,.*Proteger-Discos\.ps1'
        $toolkit | Should -Match 'AddAutoRun,PostShell,NoWait,.*Proteger-Discos\.ps1.* -Conferir'
    }
    It 'não pode ser desmarcado no build e roda da memória' {
        $toolkit | Should -Match 'Mandatory=True'
        $toolkit | Should -Match '(?m)^RunFromRam\r?$'
    }
    It 'todo script que ele chama existe' {
        [regex]::Matches($toolkit, '(?<=%ProgramFolder%\\)[\w-]+\.ps1').Value | Sort-Object -Unique | ForEach-Object {
            [IO.Path]::Combine($pastaScripts, 'BenchBoot', $_) | Should -Exist
        }
    }
}

Describe 'Scripts para o Windows PowerShell 5.1' {
    It '<Name> tem BOM, para os acentos saírem certos' -ForEach (Get-ChildItem ([IO.Path]::Combine($PSScriptRoot, '..', 'benchboot', 'scripts', 'BenchBoot')) -Filter *.ps1) {
        $bytes = [IO.File]::ReadAllBytes($_.FullName)
        $bytes[0..2] | Should -Be 0xEF, 0xBB, 0xBF
    }
}
