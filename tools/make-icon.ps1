# Draws the MeowKO Token Widget mark (white tile, near-black MeowKO cat whose eyes are ">" and a blue usage gauge) and writes Assets/icon.png (256) + Assets/icon.ico (16–256, PNG entries).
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
    function Color([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
    function Fill-Triangle($tri, $color, [float]$width) {
        $pen = New-Object System.Drawing.Pen $color, $width; $pen.LineJoin = 'Round'
        $p = [System.Drawing.PointF[]]@($tri | ForEach-Object { New-Object System.Drawing.PointF $_[0], $_[1] })
        $g.FillPolygon((New-Object System.Drawing.SolidBrush $color), $p); $g.DrawPolygon($pen, $p)
    }
    $cat = Color '#1D1D1F'; $white = [System.Drawing.Color]::White
    Fill-Triangle @(@(134,222),@(146,124),@(214,192)) $cat 44
    Fill-Triangle @(@(378,222),@(366,124),@(298,192)) $cat 44
    $head = New-Object System.Drawing.Drawing2D.GraphicsPath
    $head.AddBezier(96, 296, 96, 204, 160, 176, 256, 176); $head.AddBezier(256, 176, 352, 176, 416, 204, 416, 296)
    $head.AddBezier(416, 296, 416, 388, 352, 416, 256, 416); $head.AddBezier(256, 416, 160, 416, 96, 388, 96, 296); $head.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush $cat), $head)
    Fill-Triangle @(@(245,342),@(267,342),@(256,354)) $white 10
    $eye = New-Object System.Drawing.Pen $white, 26; $eye.StartCap = 'Round'; $eye.EndCap = 'Round'; $eye.LineJoin = 'Round'
    $g.DrawLines($eye, [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF 164, 254), (New-Object System.Drawing.PointF 208, 286), (New-Object System.Drawing.PointF 164, 318)))
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (Color '#355879')), 286, 244, 84, 84)
    $g.FillPie((New-Object System.Drawing.SolidBrush (Color '#5AB0FF')), 286, 244, 84, 84, 0, 270)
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
