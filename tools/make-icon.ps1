# Draws the MeowKO Token Widget mark (white tile, blue MeowKO cat head: soft ears with inner ears, ring head, usage wedge) and writes Assets/icon.png (256) + Assets/icon.ico (16–256, PNG entries).
param([string]$OutDir = (Join-Path $PSScriptRoot "..\src\TokenWidget.App\Assets"))
Add-Type -AssemblyName System.Drawing
function New-Mark([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($size / 512.0, $size / 512.0)
    # White tile with a thin grey edge (inset 4 so the 8-unit edge is whole), like the in-app logo.
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $o = 4; $e = 508; $r = 220
    $tile.AddArc($o, $o, $r, $r, 180, 90); $tile.AddArc($e - $r, $o, $r, $r, 270, 90)
    $tile.AddArc($e - $r, $e - $r, $r, $r, 0, 90); $tile.AddArc($o, $e - $r, $r, $r, 90, 90); $tile.CloseFigure()
    $g.FillPath([System.Drawing.Brushes]::White, $tile)
    $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#D1D1D6')), 8), $tile)
    function Fill-Ears($pts, [string]$hex, [float]$width) {
        $c = [System.Drawing.ColorTranslator]::FromHtml($hex)
        $pen = New-Object System.Drawing.Pen $c, $width; $pen.LineJoin = 'Round'
        foreach ($tri in $pts) {
            $p = [System.Drawing.PointF[]]@($tri | ForEach-Object { New-Object System.Drawing.PointF $_[0], $_[1] })
            $g.FillPolygon((New-Object System.Drawing.SolidBrush $c), $p); $g.DrawPolygon($pen, $p)
        }
    }
    Fill-Ears @(@(@(152,196),@(162,112),@(214,158)), @(@(360,196),@(350,112),@(298,158))) '#007AFF' 48
    Fill-Ears @(@(@(172,172),@(177,136),@(200,157)), @(@(340,172),@(335,136),@(312,157))) '#9CC9FF' 14
    $g.DrawEllipse((New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#007AFF')), 56), 144, 178, 224, 224)
    $g.FillPie((New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#9CC9FF'))), 188, 222, 136, 136, 270, 90)
    $g.Dispose(); return $bmp
}
New-Item -ItemType Directory -Force $OutDir | Out-Null
$sizes = 16, 24, 32, 48, 64, 256
$pngs = foreach ($s in $sizes) { $b = New-Mark $s; $ms = New-Object IO.MemoryStream; $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); if ($s -eq 256) { $b.Save((Join-Path $OutDir 'icon.png'), [System.Drawing.Imaging.ImageFormat]::Png) }; $b.Dispose(); ,$ms.ToArray() }
$out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$d.Length); $w.Write([uint32]$offset); $offset += $d.Length
}
foreach ($d in $pngs) { $w.Write($d) }
[IO.File]::WriteAllBytes((Join-Path $OutDir 'icon.ico'), $out.ToArray())
"wrote icon.png and icon.ico to $OutDir"
