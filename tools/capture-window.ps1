param(
    [string]$ProcessName = "YFTPd",
    [string]$OutFile = "screenshots\\capture.png"
)

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

$signature = @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class Win32Capture
{
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
'@

if (-not ('Win32Capture' -as [type])) {
    Add-Type -TypeDefinition $signature
}

# El proceso de PowerShell es DPI-unaware por defecto; sin esto GetWindowRect y
# CopyFromScreen usan coordenadas virtuales y recortan la ventana al 80 %.
try {
    [Win32Capture]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
} catch {
    # Si ya estaba configurado, continuamos.
}

$process = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $process) {
    throw "No se encontró el proceso '$ProcessName'."
}

$windows = New-Object System.Collections.Generic.List[object]
$callback = [Win32Capture+EnumWindowsProc]{
    param($hWnd, $lParam)
    $pidValue = 0
    [Win32Capture]::GetWindowThreadProcessId($hWnd, [ref]$pidValue) | Out-Null
    if ($pidValue -eq $process.Id -and [Win32Capture]::IsWindowVisible($hWnd)) {
        $rect = New-Object Win32Capture+RECT
        [Win32Capture]::GetWindowRect($hWnd, [ref]$rect) | Out-Null
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        if ($width -gt 200 -and $height -gt 200) {
            $windows.Add([pscustomobject]@{ Handle = $hWnd; Rect = $rect; Width = $width; Height = $height })
        }
    }
    return $true
}
[Win32Capture]::EnumWindows($callback, [IntPtr]::Zero) | Out-Null

if ($windows.Count -eq 0) {
    throw "No se encontró una ventana visible de '$ProcessName'."
}

$window = $windows | Sort-Object { $_.Width * $_.Height } -Descending | Select-Object -First 1
[Win32Capture]::ShowWindow($window.Handle, 9) | Out-Null
[Win32Capture]::SetWindowPos($window.Handle, [IntPtr](-2), 0, 0, 0, 0, 0x0001 -bor 0x0002 -bor 0x0010) | Out-Null
[Win32Capture]::SetForegroundWindow($window.Handle) | Out-Null
Start-Sleep -Milliseconds 900

$rect = New-Object Win32Capture+RECT
[Win32Capture]::GetWindowRect($window.Handle, [ref]$rect) | Out-Null
$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top

$bitmap = New-Object System.Drawing.Bitmap $width, $height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen((New-Object System.Drawing.Point $rect.Left, $rect.Top), [System.Drawing.Point]::Empty, (New-Object System.Drawing.Size $width, $height))
$directory = Split-Path -Parent $OutFile
if ($directory -and -not (Test-Path $directory)) { New-Item -ItemType Directory -Path $directory | Out-Null }
$bitmap.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose()
$bitmap.Dispose()
[Win32Capture]::SetWindowPos($window.Handle, [IntPtr](-2), 0, 0, 0, 0, 0x0001 -bor 0x0002 -bor 0x0010) | Out-Null
Write-Output "Capturado $OutFile ($width x $height)"
