<#
.SYNOPSIS
    Resumo rápido do equipamento para a ordem de serviço: placa-mãe, CPU, RAM, GPU, discos e bateria.
#>
$ErrorActionPreference = 'SilentlyContinue'

$cs   = Get-CimInstance Win32_ComputerSystem
$bios = Get-CimInstance Win32_BIOS
$mb   = Get-CimInstance Win32_BaseBoard
$cpu  = Get-CimInstance Win32_Processor
$gpu  = Get-CimInstance Win32_VideoController
$ram  = Get-CimInstance Win32_PhysicalMemory
$disk = Get-CimInstance Win32_DiskDrive

"EQUIPAMENTO : $($cs.Manufacturer) $($cs.Model)"
"SÉRIE       : $($bios.SerialNumber)"
"PLACA-MÃE   : $($mb.Manufacturer) $($mb.Product)  |  BIOS $($bios.SMBIOSBIOSVersion)"
"CPU         : $($cpu.Name.Trim())  ($($cpu.NumberOfCores) núcleos / $($cpu.NumberOfLogicalProcessors) threads)"
"RAM         : $([math]::Round(($ram | Measure-Object Capacity -Sum).Sum / 1GB)) GB em $($ram.Count) pente(s)"
foreach ($m in $ram) { "              - $([math]::Round($m.Capacity/1GB)) GB $($m.Manufacturer) $($m.PartNumber.Trim()) $($m.ConfiguredClockSpeed) MHz" }
foreach ($g in $gpu) { "GPU         : $($g.Name)  |  driver $($g.DriverVersion)" }
foreach ($d in $disk) { "DISCO       : $($d.Model)  $([math]::Round($d.Size/1GB)) GB  ($($d.InterfaceType))  status $($d.Status)" }

if ($gpu | Where-Object { $_.Name -match 'Basic Display|Básico' }) {
    Write-Warning 'GPU rodando com o driver básico da Microsoft: testes 3D (FurMark/OCCT) não vão funcionar. Carregue os drivers integrados (Menu Iniciar > System Tools > Drivers) ou use o Linux Live.'
}
