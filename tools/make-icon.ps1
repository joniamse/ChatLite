# Genera app.ico (16, 24, 32, 48, 64, 256 px) para ChatLite.
# Uso: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # Fondo: cuadrado redondeado con degradé índigo -> violeta
    $bg = New-RoundedPath (8 * $s) (8 * $s) (240 * $s) (240 * $s) (56 * $s)
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(79, 70, 229)), ([System.Drawing.Color]::FromArgb(147, 51, 234)), 45
    $g.FillPath($brush, $bg)

    # Globo de diálogo blanco
    $bubble = New-RoundedPath (48 * $s) (56 * $s) (160 * $s) (120 * $s) (36 * $s)
    $white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $g.FillPath($white, $bubble)
    $tail = @(
        (New-Object System.Drawing.PointF (78 * $s), (160 * $s)),
        (New-Object System.Drawing.PointF (70 * $s), (206 * $s)),
        (New-Object System.Drawing.PointF (118 * $s), (170 * $s))
    )
    $g.FillPolygon($white, $tail)

    # Rayo (liviano y rápido) dentro del globo
    $bolt = @(
        (New-Object System.Drawing.PointF (138 * $s), (72 * $s)),
        (New-Object System.Drawing.PointF (100 * $s), (124 * $s)),
        (New-Object System.Drawing.PointF (126 * $s), (124 * $s)),
        (New-Object System.Drawing.PointF (114 * $s), (162 * $s)),
        (New-Object System.Drawing.PointF (156 * $s), (106 * $s)),
        (New-Object System.Drawing.PointF (130 * $s), (106 * $s))
    )
    $boltBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(99, 60, 230))
    $g.FillPolygon($boltBrush, $bolt)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$sizes = 16, 24, 32, 48, 64, 256
$pngs = @(); foreach ($sz in $sizes) { $pngs += , (New-IconPng $sz) }

$out = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $out
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $len = $pngs[$i].Length
    $dim = if ($sz -ge 256) { 0 } else { $sz }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$len); $bw.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush()
$dest = Join-Path (Split-Path $PSScriptRoot -Parent) 'app.ico'
[System.IO.File]::WriteAllBytes($dest, $out.ToArray())
Write-Output "Icono generado: $dest"
