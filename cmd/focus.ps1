Add-Type @"
using System; using System.Runtime.InteropServices;
public class W { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c); [DllImport("user32.dll")] public static extern void keybd_event(byte b, byte s, int f, int e); }
"@
$p = Get-Process Unity | Where-Object {$_.MainWindowTitle} | Select-Object -First 1
[W]::keybd_event(0x12,0,0,0); [W]::ShowWindow($p.MainWindowHandle,9); [W]::SetForegroundWindow($p.MainWindowHandle); [W]::keybd_event(0x12,0,2,0)
Start-Sleep -Milliseconds 700
Add-Type -AssemblyName System.Windows.Forms
[System.Windows.Forms.SendKeys]::SendWait("^r")
