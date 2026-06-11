param(
    [Parameter(Mandatory)][string]$ExePath,
    [string]$Keys = "",
    [Parameter(Mandatory)][string]$Out
)

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$member = @'
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
public struct RECT { public int L, T, R, B; }
'@
Add-Type -Name Native -Namespace WF -MemberDefinition $member

$p = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 2

$shell = New-Object -ComObject WScript.Shell
$shell.AppActivate($p.Id) | Out-Null
Start-Sleep -Milliseconds 500

if ($Keys -ne "") {
    # Only send keys if our window truly owns the foreground.
    [uint32]$fgPid = 0
    [WF.Native]::GetWindowThreadProcessId([WF.Native]::GetForegroundWindow(), [ref]$fgPid) | Out-Null
    if ($fgPid -ne $p.Id) {
        Stop-Process -Id $p.Id -ErrorAction SilentlyContinue
        Write-Output "ABORT: foreground pid is $fgPid, not $($p.Id) - no keys sent"
        exit 1
    }
    [System.Windows.Forms.SendKeys]::SendWait($Keys)
}
Start-Sleep -Milliseconds 700

$r = New-Object WF.Native+RECT
[WF.Native]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
$bmp = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
$bmp.Save($Out)
$g.Dispose()
$bmp.Dispose()
Stop-Process -Id $p.Id -ErrorAction SilentlyContinue
Write-Output "saved $Out"
