<#
.SYNOPSIS
    Funções que mantêm os discos internos do equipamento intactos no BB Live.

.DESCRIPTION
    Só define funções: quem usa importa com ponto (. Discos.ps1).
    A primeira barreira é a política de discos gravada na imagem (BenchBoot-Toolkit.script), que
    vale antes de qualquer script. Estas funções conferem o resultado e corrigem o que escapar.
#>

# USB fica de fora: é onde estão o próprio pendrive e os discos que o técnico liga para trabalhar.
# Os virtuais são imagens montadas pelo BB Live, não discos do equipamento.
$BarramentosLiberados = 'USB', 'Virtual', 'File Backed Virtual'

$EspacoMinimoDosLaudos = 10MB
$RotuloDoBootDoVentoy = 'VTOYEFI'

function Get-TextosDosDiscos {
    param([string]$Cultura = (Get-UICulture).Name)

    if ($Cultura -like 'pt*') {
        return @{
            Idioma             = 'pt'
            Titulo             = 'DISCOS INTERNOS'
            Protegido          = 'protegido (desligado e sem gravação)'
            NaoProtegido       = 'NÃO PROTEGIDO'
            EstavaLigado       = 'estava ligado: o Windows Live pode ter alterado este disco'
            SemDiscos          = 'Nenhum disco interno encontrado.'
            TudoCerto          = 'Discos internos bloqueados contra gravação.'
            Atencao            = 'ATENÇÃO: há disco interno sem proteção. Se ele precisa ficar intacto, desligue o equipamento agora.'
            SemConferencia     = 'ATENÇÃO: não foi possível conferir os discos internos. Se eles precisam ficar intactos, desligue o equipamento agora.'
            ExplicaLiberar     = 'Libere um disco só para trabalhar nele, por exemplo para instalar o Windows. Depois de liberado, o Windows Live pode gravar nele.'
            QualDisco          = 'Número do disco a liberar (Enter cancela)'
            Confirme           = 'Para liberar o disco {0} ({1}, {2} GB), digite LIBERAR'
            PalavraLiberar     = 'LIBERAR'
            Liberado           = 'Disco {0} liberado. Para bloquear de novo, use o atalho "Proteger discos internos".'
            Cancelado          = 'Nada foi alterado.'
            NadaParaLiberar    = 'Nenhum disco protegido para liberar.'
            Feche              = 'Pressione Enter para fechar'
        }
    }
    return @{
        Idioma             = 'en'
        Titulo             = 'INTERNAL DISKS'
        Protegido          = 'protected (offline and read-only)'
        NaoProtegido       = 'NOT PROTECTED'
        EstavaLigado       = 'was online: the live Windows may have changed this disk'
        SemDiscos          = 'No internal disk found.'
        TudoCerto          = 'Internal disks are locked against writing.'
        Atencao            = 'WARNING: an internal disk is not protected. If it must stay untouched, turn the computer off now.'
        SemConferencia     = 'WARNING: the internal disks could not be checked. If they must stay untouched, turn the computer off now.'
        ExplicaLiberar     = 'Unlock a disk only to work on it, for example to install Windows. Once unlocked, the live Windows can write to it.'
        QualDisco          = 'Number of the disk to unlock (Enter cancels)'
        Confirme           = 'To unlock disk {0} ({1}, {2} GB), type UNLOCK'
        PalavraLiberar     = 'UNLOCK'
        Liberado           = 'Disk {0} unlocked. To lock it again, use the "Protect internal disks" shortcut.'
        Cancelado          = 'Nothing was changed.'
        NadaParaLiberar    = 'No protected disk to unlock.'
        Feche              = 'Press Enter to close'
    }
}

function Test-DiscoProtegivel($Disco) {
    return "$($Disco.BusType)" -notin $BarramentosLiberados
}

function Test-DiscoProtegido($Disco) {
    return [bool]($Disco.IsOffline -and $Disco.IsReadOnly)
}

<#
    Desliga e bloqueia contra gravação cada disco interno. Relê o disco depois, porque um comando
    aceito sem efeito não pode aparecer como proteção.
#>
function Protect-DiscosInternos {
    $internos = @(Get-Disk -ErrorAction Stop | Where-Object { Test-DiscoProtegivel $_ } | Sort-Object Number)
    foreach ($disco in $internos) {
        $numero = $disco.Number
        $estavaLigado = -not $disco.IsOffline
        $erro = $null
        try {
            if (-not $disco.IsOffline)  { Set-Disk -Number $numero -IsOffline $true -ErrorAction Stop }
            if (-not $disco.IsReadOnly) { Set-Disk -Number $numero -IsReadOnly $true -ErrorAction Stop }
            $disco = Get-Disk -Number $numero -ErrorAction Stop
        } catch {
            $erro = $_.Exception.Message
        }
        [pscustomobject]@{
            Numero       = $numero
            Nome         = "$($disco.FriendlyName)".Trim()
            TamanhoGB    = [math]::Round($disco.Size / 1GB)
            Protegido    = (-not $erro) -and (Test-DiscoProtegido $disco)
            EstavaLigado = $estavaLigado
            Erro         = $erro
        }
    }
}

function Get-DiscosProtegidos {
    return @(Get-Disk -ErrorAction Stop |
        Where-Object { (Test-DiscoProtegivel $_) -and ($_.IsOffline -or $_.IsReadOnly) } | Sort-Object Number)
}

function Unlock-DiscoInterno([Parameter(Mandatory)][int]$Numero) {
    if ($Numero -notin @(Get-DiscosProtegidos).Number) { throw "Disco $Numero não está na lista de discos protegidos." }
    Set-Disk -Number $Numero -IsReadOnly $false -ErrorAction Stop
    Set-Disk -Number $Numero -IsOffline $false -ErrorAction Stop
}

function ConvertTo-NumeroDeDisco([string]$Texto, [int[]]$Validos) {
    $numero = 0
    if ([int]::TryParse($Texto.Trim(), [ref]$numero) -and $numero -in $Validos) { return $numero }
    return $null
}

# Um item por partição com letra, só dos discos USB.
function Get-VolumesUsb {
    foreach ($disco in @(Get-Disk -ErrorAction SilentlyContinue | Where-Object { "$($_.BusType)" -eq 'USB' })) {
        foreach ($particao in @(Get-Partition -DiskNumber $disco.Number -ErrorAction SilentlyContinue | Where-Object DriveLetter)) {
            $volume = $particao | Get-Volume -ErrorAction SilentlyContinue
            if (-not $volume) { continue }
            [pscustomobject]@{
                Disco          = $disco.Number
                Raiz           = "$($particao.DriveLetter):\"
                Rotulo         = $volume.FileSystemLabel
                Livre          = $volume.SizeRemaining
                SomenteLeitura = [bool]($disco.IsReadOnly -or $particao.IsReadOnly)
            }
        }
    }
}

# O BB Maker grava o benchboot.json; o pendrive montado à mão é reconhecido pela ISO do BB Live.
function Test-PendriveDoBenchBoot([string]$Raiz) {
    return (Test-Path (Join-Path $Raiz 'benchboot.json')) -or (Test-Path (Join-Path $Raiz 'BB-Live.iso'))
}

<#
    Pasta dos laudos no pendrive do BenchBoot, em qualquer partição dele. Sem o pendrive, usa a
    memória (some ao desligar): nunca um disco do equipamento nem outro disco USB.
#>
function Get-PastaLaudos([string]$Memoria = "$env:SystemDrive\") {
    $volumes = @(Get-VolumesUsb)
    $principal = $volumes | Where-Object { Test-PendriveDoBenchBoot $_.Raiz } | Select-Object -First 1
    if ($principal) {
        $doPendrive = @($principal) + @($volumes | Where-Object { $_.Disco -eq $principal.Disco -and $_.Raiz -ne $principal.Raiz })
        foreach ($volume in $doPendrive) {
            if ($volume.SomenteLeitura -or $volume.Livre -lt $EspacoMinimoDosLaudos -or $volume.Rotulo -eq $RotuloDoBootDoVentoy) { continue }
            try {
                $pasta = Join-Path $volume.Raiz 'Laudos'
                New-Item -ItemType Directory -Force -Path $pasta -ErrorAction Stop | Out-Null
                return [pscustomobject]@{ Pasta = $pasta; NoPendrive = $true }
            } catch {
                Write-Verbose "Sem gravação em $($volume.Raiz): $($_.Exception.Message)"
            }
        }
    }
    $pasta = Join-Path $Memoria 'Laudos'
    New-Item -ItemType Directory -Force -Path $pasta | Out-Null
    return [pscustomobject]@{ Pasta = $pasta; NoPendrive = $false }
}
