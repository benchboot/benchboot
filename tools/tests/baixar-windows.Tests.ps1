#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.5.0' }

BeforeAll {
    # Carrega só as funções: o script não executa nada quando é importado com ponto.
    . (Join-Path $PSScriptRoot '..' 'baixar-windows.ps1')
}

Describe 'Select-ReleaseWindows' {
    It 'escolhe a build mais nova do Windows pedido, comparando como versão' {
        $tags = @('win11-v26200.9999.0', 'win11-v26200.10251.0', 'win11-v26200.10251.1', 'win10-v19045.9999.0', 'v0.1.0')
        Select-ReleaseWindows -Tags $tags -Windows '11' | Should -Be 'win11-v26200.10251.1'
        Select-ReleaseWindows -Tags $tags -Windows '10' | Should -Be 'win10-v19045.9999.0'
    }

    It 'devolve nada quando não há Release do Windows pedido' {
        Select-ReleaseWindows -Tags @('v0.1.0') -Windows '11' | Should -BeNullOrEmpty
    }
}

Describe 'ConvertFrom-Sha256Sums' {
    It 'lê o formato do sha256sum, com ou sem asterisco' {
        $r = ConvertFrom-Sha256Sums -Texto "$('a' * 64) *x.iso.001`n# comentário`n$('B' * 64)  x.iso`n"
        $r['x.iso.001'] | Should -Be ('a' * 64)
        $r['x.iso'] | Should -Be ('b' * 64)
        $r.Count | Should -Be 2
    }
}

Describe 'Join-PartesIso' {
    BeforeEach {
        $script:pasta = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid())
        New-Item -ItemType Directory -Path $pasta | Out-Null
        $bytes = [byte[]]::new(2500)
        [Random]::new(7).NextBytes($bytes)
        $script:hashIso = ([Security.Cryptography.SHA256]::HashData($bytes) | ForEach-Object { $_.ToString('x2') }) -join ''
        $script:hashes = @{ 'w.iso' = $hashIso }
        for ($i = 0; $i -lt 3; $i++) {
            $nome = 'w.iso.{0:000}' -f ($i + 1)
            $pedaco = $bytes[($i * 1000)..([Math]::Min(2499, $i * 1000 + 999))]
            [IO.File]::WriteAllBytes((Join-Path $pasta $nome), [byte[]]$pedaco)
            $hashes[$nome] = (Get-FileHash (Join-Path $pasta $nome) -Algorithm SHA256).Hash.ToLower()
        }
    }
    AfterEach { Remove-Item $pasta -Recurse -Force }

    It 'confere cada parte, junta em ordem e confere a ISO inteira' {
        $iso = Join-PartesIso -Pasta $pasta -NomeIso 'w.iso' -Hashes $hashes
        (Get-FileHash $iso -Algorithm SHA256).Hash.ToLower() | Should -Be $hashIso
    }

    It 'recusa parte com hash diferente antes de juntar' {
        $hashes['w.iso.002'] = '0' * 64
        { Join-PartesIso -Pasta $pasta -NomeIso 'w.iso' -Hashes $hashes } | Should -Throw '*w.iso.002*' -ExceptionType ([IO.InvalidDataException])
        Test-Path (Join-Path $pasta 'w.iso') | Should -BeFalse
    }

    It 'recusa quando falta o hash da ISO inteira' {
        $hashes.Remove('w.iso')
        { Join-PartesIso -Pasta $pasta -NomeIso 'w.iso' -Hashes $hashes } | Should -Throw '*w.iso*' -ExceptionType ([IO.InvalidDataException])
    }

    It 'apaga a ISO remontada se o hash final não conferir' {
        $hashes['w.iso'] = '0' * 64
        { Join-PartesIso -Pasta $pasta -NomeIso 'w.iso' -Hashes $hashes } | Should -Throw '*não confere*' -ExceptionType ([IO.InvalidDataException])
        Test-Path (Join-Path $pasta 'w.iso') | Should -BeFalse
    }

    It 'mantém o erro de integridade mesmo se não conseguir apagar a ISO' {
        $hashes['w.iso'] = '0' * 64
        Mock Remove-Item { throw [IO.IOException]::new('arquivo em uso') } -ParameterFilter { "$Path" -like '*w.iso' }
        { Join-PartesIso -Pasta $pasta -NomeIso 'w.iso' -Hashes $hashes } | Should -Throw '*não confere*' -ExceptionType ([IO.InvalidDataException])
    }
}

Describe 'Get-WindowsAtualizado' {
    It 'falha de acesso não vira erro de integridade, mesmo com "hash" no nome do repositório' {
        Mock Get-Command { $true }
        function gh { $global:LASTEXITCODE = 1 }
        $erro = $null
        try { Get-WindowsAtualizado -Destino $TestDrive -Windows '11' -RepoWindows 'benchboot/windows-hash' } catch { $erro = $_ }
        $erro | Should -Not -BeNullOrEmpty
        $erro.Exception | Should -Not -BeOfType ([IO.InvalidDataException])
    }

    It 'usa uma pasta temporária própria em cada execução' {
        Mock Get-Command { $true }
        function gh {
            if ($args[0] -eq 'api') { $global:LASTEXITCODE = 0; 'win11-v26200.10251.0'; return }
            $global:LASTEXITCODE = 1
        }
        $script:pastas = @()
        Mock New-Item { $script:pastas += $Path } -ParameterFilter { $ItemType -eq 'Directory' }
        1..2 | ForEach-Object { try { Get-WindowsAtualizado -Destino $TestDrive -Windows '11' -RepoWindows 'x/y' } catch { } }
        $script:pastas.Count | Should -Be 2
        $script:pastas[0] | Should -Not -Be $script:pastas[1]
    }
}
