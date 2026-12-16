<#
.SYNOPSIS
    Laudo de bateria BenchBoot: capacidade de fábrica x atual, desgaste, ciclos e,
    opcionalmente, um teste de descarga para estimar a autonomia real.

.DESCRIPTION
    Lê as classes WMI de bateria (root\wmi) expostas pelo driver ACPI de bateria do Windows.
    Funciona no Windows instalado e no BB Live (precisa do componente WMI/PowerShell).
    Salva o laudo em <pendrive>\Laudos ou, se não houver pendrive gravável, em X:\Laudos.

.PARAMETER TesteDescargaMinutos
    Se maior que zero, desconecte o carregador e o script mede a descarga por N minutos.
#>
[CmdletBinding()]
param(
    [int]$TesteDescargaMinutos = 0,
    [int]$IntervaloSegundos = 30
)

$ErrorActionPreference = 'Stop'

function Get-PastaLaudos {
    $usb = Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=2' -ErrorAction SilentlyContinue |
        Where-Object { $_.FreeSpace -gt 10MB } | Select-Object -First 1
    $raiz = if ($usb) { $usb.DeviceID + '\' } else { $env:SystemDrive + '\' }
    $pasta = Join-Path $raiz 'Laudos'
    New-Item -ItemType Directory -Force -Path $pasta | Out-Null
    return $pasta
}

function Get-Baterias {
    $static  = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData          -ErrorAction SilentlyContinue)
    $full    = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction SilentlyContinue)
    $cycles  = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryCycleCount          -ErrorAction SilentlyContinue)
    $status  = @(Get-CimInstance -Namespace root\wmi -ClassName BatteryStatus              -ErrorAction SilentlyContinue)

    for ($i = 0; $i -lt $static.Count; $i++) {
        $design = [double]$static[$i].DesignedCapacity
        $atual  = if ($full.Count -gt $i) { [double]$full[$i].FullChargedCapacity } else { $null }
        [pscustomobject]@{
            Indice              = $i
            Fabricante          = $static[$i].ManufactureName
            Modelo              = $static[$i].DeviceName
            NumeroSerie         = $static[$i].SerialNumber
            Quimica             = $static[$i].Chemistry
            CapacidadeFabrica_mWh = $design
            CapacidadeAtual_mWh   = $atual
            Saude_pct           = if ($design -gt 0 -and $atual) { [math]::Round($atual / $design * 100, 1) } else { $null }
            Desgaste_pct        = if ($design -gt 0 -and $atual) { [math]::Round(100 - ($atual / $design * 100), 1) } else { $null }
            Ciclos              = if ($cycles.Count -gt $i) { $cycles[$i].CycleCount } else { $null }
            Tensao_mV           = if ($status.Count -gt $i) { $status[$i].Voltage } else { $null }
            CargaRestante_mWh   = if ($status.Count -gt $i) { $status[$i].RemainingCapacity } else { $null }
            NaTomada            = if ($status.Count -gt $i) { $status[$i].PowerOnline } else { $null }
        }
    }
}

function Get-Classificacao([double]$saude) {
    if ($saude -ge 80) { 'BOA' } elseif ($saude -ge 60) { 'DESGASTADA' } else { 'TROCAR' }
}

$baterias = @(Get-Baterias)
if ($baterias.Count -eq 0) {
    Write-Warning 'Nenhuma bateria encontrada via WMI. Em desktop isso é esperado.'
    Write-Warning 'Em notebook: o driver ACPI de bateria pode não ter carregado no WinPE. Use o BatteryInfoView ou o Linux Live.'
    exit 2
}

$sistema = Get-CimInstance Win32_ComputerSystem
$bios    = Get-CimInstance Win32_BIOS
$agora   = Get-Date

$linhas = @()
$linhas += 'LAUDO DE BATERIA - BENCHBOOT'
$linhas += "Data: $($agora.ToString('dd/MM/yyyy HH:mm'))"
$linhas += "Equipamento: $($sistema.Manufacturer) $($sistema.Model)  |  Série/BIOS: $($bios.SerialNumber)"
$linhas += ''
foreach ($b in $baterias) {
    $linhas += "Bateria $($b.Indice): $($b.Fabricante) $($b.Modelo)  S/N $($b.NumeroSerie)"
    $linhas += "  Capacidade de fábrica : $($b.CapacidadeFabrica_mWh) mWh"
    $linhas += "  Capacidade atual      : $($b.CapacidadeAtual_mWh) mWh"
    $linhas += "  Saúde                 : $($b.Saude_pct) %  (desgaste $($b.Desgaste_pct) %)  => $(Get-Classificacao $b.Saude_pct)"
    $linhas += "  Ciclos de carga       : $($b.Ciclos)"
    $linhas += "  Tensão                : $($b.Tensao_mV) mV"
    $linhas += ''
}

if ($TesteDescargaMinutos -gt 0) {
    Write-Host "`nTESTE DE DESCARGA: desconecte o carregador. Começa em 15 segundos..." -ForegroundColor Yellow
    Start-Sleep 15
    if ((Get-Baterias)[0].NaTomada) { Write-Warning 'O notebook ainda está na tomada; o resultado não vale.' }

    $amostras = @()
    $fim = (Get-Date).AddMinutes($TesteDescargaMinutos)
    while ((Get-Date) -lt $fim) {
        $b = (Get-Baterias)[0]
        $amostras += [pscustomobject]@{ Hora = Get-Date; Carga_mWh = [double]$b.CargaRestante_mWh; Tensao_mV = $b.Tensao_mV }
        Write-Host ("{0:HH:mm:ss}  carga {1} mWh  tensão {2} mV" -f (Get-Date), $b.CargaRestante_mWh, $b.Tensao_mV)
        Start-Sleep $IntervaloSegundos
    }

    $inicio = $amostras[0]; $ultimo = $amostras[-1]
    $horas  = ($ultimo.Hora - $inicio.Hora).TotalHours
    $gasto  = $inicio.Carga_mWh - $ultimo.Carga_mWh
    $linhas += "TESTE DE DESCARGA ($TesteDescargaMinutos min)"
    if ($horas -gt 0 -and $gasto -gt 0) {
        $consumo_mW = $gasto / $horas
        $autonomia  = $baterias[0].CapacidadeAtual_mWh / $consumo_mW
        $linhas += "  Consumo médio         : $([math]::Round($consumo_mW / 1000, 1)) W"
        $linhas += "  Autonomia estimada    : $([math]::Round($autonomia, 1)) h com carga cheia (nesta carga de uso)"
    } else {
        $linhas += '  Sem queda de carga medida: carregador conectado ou leitura indisponível.'
    }
    $linhas += "  Menor tensão          : $(($amostras | Measure-Object Tensao_mV -Minimum).Minimum) mV"
    $linhas += ''
}

$texto = $linhas -join [Environment]::NewLine
Write-Host "`n$texto"

$pasta   = Get-PastaLaudos
$arquivo = Join-Path $pasta ("Bateria_{0}_{1}.txt" -f ($sistema.Model -replace '[^\w-]', '_'), $agora.ToString('yyyyMMdd_HHmm'))
Set-Content -Path $arquivo -Value $texto -Encoding UTF8
Write-Host "`nLaudo salvo em $arquivo" -ForegroundColor Green
