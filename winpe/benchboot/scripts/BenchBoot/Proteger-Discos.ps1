<#
.SYNOPSIS
    Protege os discos internos do equipamento contra gravação e mostra o resultado.

.DESCRIPTION
    Roda escondido antes da área de trabalho e, com -Conferir, de novo depois dela, na tela. A
    segunda vez pega discos que só aparecem quando os drivers terminam de carregar.

.PARAMETER Conferir
    Mostra também os discos que estavam ligados na primeira vez. Fecha sozinho se estiver tudo certo.
#>
[CmdletBinding()]
param([switch]$Conferir)

. (Join-Path $PSScriptRoot 'Discos.ps1')
$textos = Get-TextosDosDiscos
$registro = Join-Path $env:SystemDrive 'BenchBoot-discos.txt'   # na memória: X:

$tudoCerto = $false
try {
    $discos = @(Protect-DiscosInternos)
    $ligadosAntes = @()
    if ($Conferir) {
        # Sem o registro, a primeira passagem não rodou: não dá para afirmar nada sobre o início.
        $ligadosAntes = @(Get-Content $registro -ErrorAction Stop | Where-Object { $_ } | ForEach-Object { [int]$_ })
    } else {
        Set-Content -Path $registro -Value @($discos | Where-Object EstavaLigado | ForEach-Object Numero)
    }

    Write-Host "`n$($textos.Titulo)`n" -ForegroundColor Cyan
    if ($discos.Count -eq 0) { Write-Host $textos.SemDiscos }
    foreach ($d in $discos) {
        $situacao = if ($d.Protegido) { $textos.Protegido } else { $textos.NaoProtegido }
        $cor = if ($d.Protegido) { 'Green' } else { 'Red' }
        Write-Host "  $($d.Numero)  $($d.Nome)  $($d.TamanhoGB) GB  $situacao" -ForegroundColor $cor
        if ($d.Erro) { Write-Host "     $($d.Erro)" -ForegroundColor Red }
        if ($d.EstavaLigado -or $d.Numero -in $ligadosAntes) { Write-Host "     $($textos.EstavaLigado)" -ForegroundColor Yellow }
    }

    $desprotegidos = @($discos | Where-Object { -not $_.Protegido })
    $alterados = @($discos | Where-Object { $_.EstavaLigado -or $_.Numero -in $ligadosAntes })
    if ($desprotegidos.Count -gt 0) {
        Write-Host "`n$($textos.Atencao)" -ForegroundColor Red
    } else {
        Write-Host "`n$($textos.TudoCerto)" -ForegroundColor Green
        $tudoCerto = $alterados.Count -eq 0
    }
} catch {
    Write-Host "`n$($textos.SemConferencia)`n$($_.Exception.Message)" -ForegroundColor Red
}

if ($Conferir) {
    if ($tudoCerto) { Start-Sleep -Seconds 6 } else { Read-Host "`n$($textos.Feche)" | Out-Null }
}
