param([string]$Out, [int]$Seconds = 4, [int]$X = 1780, [int]$Y = 380, [int]$W = 140, [int]$H = 260)
# Records a small screen region as fast as possible, saving each frame with its timestamp (ms).
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System.Runtime.InteropServices;
public struct Pt { public int X, Y; }
public static class Dpi { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt p); }
"@
[Dpi]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Out | Out-Null
Get-ChildItem $Out -Filter *.png | Remove-Item
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$sw = [System.Diagnostics.Stopwatch]::StartNew()
$frames = New-Object System.Collections.Generic.List[object]
while ($sw.ElapsedMilliseconds -lt $Seconds * 1000) {
    $g.CopyFromScreen($X, $Y, 0, 0, $bmp.Size)
    $pt = New-Object Pt; [Dpi]::GetCursorPos([ref]$pt) | Out-Null
    $frames.Add(@($sw.ElapsedMilliseconds, $bmp.Clone(), $pt.X))
}
foreach ($f in $frames) { $f[1].Save((Join-Path $Out ("{0:D5}.png" -f $f[0])), [System.Drawing.Imaging.ImageFormat]::Png) }
"frames: $($frames.Count)"
# Cursor moves (x changes of more than 50 px), so the analyzer's frame times can be compared with when the mouse left.
$lastX = $null
foreach ($f in $frames) { if ($null -eq $lastX -or [math]::Abs($f[2] - $lastX) -gt 50) { "cursor x={0} at {1} ms" -f $f[2], $f[0]; $lastX = $f[2] } }
