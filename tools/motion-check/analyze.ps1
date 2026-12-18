param([string]$Dir)
# For each frame: how many pixels differ from the last frame (tab hidden), and the leftmost differing column.
Add-Type -AssemblyName System.Drawing
$files = Get-ChildItem $Dir -Filter *.png | Sort-Object Name
$ref = [System.Drawing.Bitmap]::FromFile($files[-1].FullName)
$prev = -1
foreach ($f in $files) {
    $b = [System.Drawing.Bitmap]::FromFile($f.FullName)
    $diff = 0; $minX = 9999
    for ($y = 0; $y -lt $b.Height; $y += 3) {
        for ($x = 0; $x -lt $b.Width; $x += 2) {
            $p = $b.GetPixel($x, $y); $q = $ref.GetPixel($x, $y)
            if ([math]::Abs($p.R - $q.R) + [math]::Abs($p.G - $q.G) + [math]::Abs($p.B - $q.B) -gt 40) { $diff++; if ($x -lt $minX) { $minX = $x } }
        }
    }
    $b.Dispose()
    if ($diff -ne $prev) { "{0,6} ms  diff={1,5}  leftEdge={2}" -f [int]$f.BaseName, $diff, $(if ($minX -eq 9999) { '-' } else { $minX }) }
    $prev = $diff
}
