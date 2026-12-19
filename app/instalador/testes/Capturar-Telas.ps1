#Requires -Version 7.4
<#
  Abre o instalador de verdade (sem modo silencioso) e salva uma imagem de cada tela, nos temas
  escuro e claro do Windows, para revisão visual no PR (artefato telas-instalador).
  Instala só para o usuário e desinstala no fim.
#>
param(
    [Parameter(Mandatory)] [string] $Setup,
    [Parameter(Mandatory)] [string] $Saida
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Win32 -Name Janela -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
New-Item -ItemType Directory -Force $Saida | Out-Null
$tema = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
New-Item -Force $tema | Out-Null

function Get-JanelaDoInstalador {
    $limite = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $limite) {
        $p = Get-Process | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle -like '*BB Maker*' -and $_.ProcessName -ne 'BenchBoot' } | Select-Object -First 1
        if ($p) { return $p }
        Start-Sleep -Milliseconds 300
    }
    throw 'A janela do instalador não apareceu.'
}

function Save-Tela([System.Diagnostics.Process] $Processo, [string] $Nome) {
    [Win32.Janela]::SetForegroundWindow($Processo.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 700
    $r = New-Object Win32.Janela+RECT
    # Moldura visível (sem a sombra), pelo DWM; se falhar, o retângulo da janela.
    if ([Win32.Janela]::DwmGetWindowAttribute($Processo.MainWindowHandle, 9, [ref] $r, 16) -ne 0) {
        [Win32.Janela]::GetWindowRect($Processo.MainWindowHandle, [ref] $r) | Out-Null
    }
    $l = $r.Right - $r.Left; $a = $r.Bottom - $r.Top
    $imagem = New-Object System.Drawing.Bitmap $l, $a
    $g = [System.Drawing.Graphics]::FromImage($imagem)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $imagem.Size)
    $imagem.Save((Join-Path $Saida "$Nome.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $imagem.Dispose()
    Write-Host "Tela salva: $Nome ($l x $a)"
}

function Send-Tecla([System.Diagnostics.Process] $Processo, [string] $Tecla) {
    [Win32.Janela]::SetForegroundWindow($Processo.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 300
    [System.Windows.Forms.SendKeys]::SendWait($Tecla)
}

foreach ($nomeTema in 'escuro', 'claro') {
    Set-ItemProperty $tema AppsUseLightTheme -Value ([int]($nomeTema -eq 'claro')) -Type DWord
    $instalador = Start-Process $Setup -ArgumentList '/LANG=ptbr' -PassThru
    $janela = Get-JanelaDoInstalador
    Start-Sleep -Seconds 2
    Save-Tela $janela "1-escolha-$nomeTema"
    if ($nomeTema -eq 'claro') {
        Get-Process | Where-Object MainWindowTitle -like '*BB Maker*' | Stop-Process -Force
        Get-Process | Where-Object { $_.Path -like "$env:TEMP\is-*" } | Stop-Process -Force -ErrorAction SilentlyContinue
        continue
    }
    Send-Tecla $janela '{ENTER}'
    Start-Sleep -Milliseconds 800
    Save-Tela $janela "2-instalando-$nomeTema"
    $instalador.WaitForExit(1) | Out-Null
    Start-Sleep -Seconds 15
    $janela = Get-JanelaDoInstalador
    Save-Tela $janela "3-pronto-$nomeTema"
    # Desmarca "Abrir o BB Maker agora" (foco na lista) e conclui.
    Send-Tecla $janela ' '
    Send-Tecla $janela '{ENTER}'
    $instalador.WaitForExit(30000) | Out-Null
    Get-Process BenchBoot -ErrorAction SilentlyContinue | Stop-Process -Force
}

$chave = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{AE7231C5-DD0D-49F3-A715-0D043B192084}_is1'
if (Test-Path $chave) {
    $u = (Get-ItemProperty $chave).QuietUninstallString
    if ($u -match '^"(?<exe>[^"]+)"') { Start-Process $Matches.exe '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait }
}
