<#
    Teste em disco virtual, só para Windows e como administrador (roda no CI, ver tools.yml).
    Prova as funções de proteção. Não prova o boot do BB Live, que é da VM e da bancada.
#>
BeforeAll {
    . ([IO.Path]::Combine($PSScriptRoot, '..', 'benchboot', 'scripts', 'BenchBoot', 'Discos.ps1'))

    function Invoke-Diskpart([string[]]$Comandos) {
        $roteiro = New-TemporaryFile
        Set-Content $roteiro $Comandos
        $saida = diskpart /s $roteiro
        if ($LASTEXITCODE -ne 0) { throw ($saida -join "`n") }
    }

    function Get-HashDoDisco([int]$Numero) {
        # Lê só até o tamanho do disco: num disco físico, ler além do fim é erro, não fim de arquivo.
        $falta = (Get-Disk -Number $Numero).Size
        $bloco = [byte[]]::new(1MB)
        $sha = [Security.Cryptography.IncrementalHash]::CreateHash('SHA256')
        $leitor = [IO.FileStream]::new("\\.\PhysicalDrive$Numero", 'Open', 'Read', 'ReadWrite', 0)
        try {
            while ($falta -gt 0) {
                $lidos = $leitor.Read($bloco, 0, [int][math]::Min($falta, $bloco.Length))
                if ($lidos -le 0) { throw "A leitura parou a $falta bytes do fim do disco." }
                $sha.AppendData($bloco, 0, $lidos)
                $falta -= $lidos
            }
            return [Convert]::ToHexString($sha.GetHashAndReset())
        } finally { $leitor.Dispose(); $sha.Dispose() }
    }

    $script:vhd = Join-Path $env:RUNNER_TEMP 'interno.vhd'
    Invoke-Diskpart "create vdisk file=`"$vhd`" maximum=128 type=fixed", "select vdisk file=`"$vhd`"", 'attach vdisk'
    $script:numero = (Get-Disk | Where-Object Location -EQ $vhd).Number
    if ($null -eq $numero) { throw 'O disco virtual não apareceu no Get-Disk.' }
    Initialize-Disk -Number $numero -PartitionStyle GPT
    $script:letra = (New-Partition -DiskNumber $numero -UseMaximumSize -AssignDriveLetter |
        Format-Volume -FileSystem NTFS -Confirm:$false).DriveLetter
    Set-Content "${letra}:\cliente.txt" 'arquivo do cliente'

    # O disco virtual faz o papel do disco interno, e nenhum outro disco da máquina é tocado.
    function Test-DiscoProtegivel($Disco) { return $Disco.Number -eq $numero }
}

AfterAll {
    if ($vhd) { Invoke-Diskpart "select vdisk file=`"$vhd`"", 'detach vdisk' }
}

Describe 'Disco interno no Windows' {
    It 'fica desligado e sem gravação' {
        $r = @(Protect-DiscosInternos)
        $r.Count | Should -Be 1
        $r[0].Erro | Should -BeNullOrEmpty
        $r[0].Protegido | Should -BeTrue
        Test-Path "${letra}:\" | Should -BeFalse
    }

    It 'tem o mesmo SHA-256 depois de conferido de novo e de uma tentativa de gravação' {
        $antes = Get-HashDoDisco $numero
        {
            $disco = [IO.FileStream]::new("\\.\PhysicalDrive$numero", 'Open', 'ReadWrite', 'ReadWrite', 0)
            try { $disco.Position = 64MB; $disco.Write([byte[]]::new(4096), 0, 4096); $disco.Flush($true) } finally { $disco.Dispose() }
        } | Should -Throw '*write protected*'
        @(Protect-DiscosInternos)[0].EstavaLigado | Should -BeFalse
        Update-HostStorageCache
        Get-HashDoDisco $numero | Should -Be $antes
    }

    It 'volta a aceitar gravação depois de liberado' {
        Unlock-DiscoInterno -Numero $numero
        $particao = Get-Partition -DiskNumber $numero | Where-Object Type -EQ 'Basic'
        if (-not $particao.DriveLetter) { $particao | Add-PartitionAccessPath -AssignDriveLetter; $particao = $particao | Get-Partition }
        Get-Content "$($particao.DriveLetter):\cliente.txt" | Should -Be 'arquivo do cliente'
        { Set-Content "$($particao.DriveLetter):\novo.txt" 'ok' -ErrorAction Stop } | Should -Not -Throw
    }
}
