# Genera docs\img\social-preview.png (1280x640): la imagen que muestran WhatsApp, redes y GitHub
# al compartir el link del repositorio. Se sube en GitHub: Settings > General > Social preview.
# Uso: powershell -ExecutionPolicy Bypass -File tools\make-social-preview.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$W = 1280; $H = 640

function Rounded([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}
function C([int]$r, [int]$g, [int]$b, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, $r, $g, $b) }

$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'

# Fondo oscuro con un brillo violeta suave arriba a la izquierda
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Rectangle 0, 0, $W, $H), (C 11 20 26), (C 20 24 40), 35
$g.FillRectangle($bg, 0, 0, $W, $H)
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath; $glow.AddEllipse(-260, -320, 900, 760)
$gb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
$gb.CenterColor = (C 99 70 229 70); $gb.SurroundColors = @((C 99 70 229 0)); $g.FillPath($gb, $glow)

# Captura de la app a la derecha, con sombra y bordes redondeados (se corta en el borde a propósito)
$shot = [System.Drawing.Image]::FromFile((Join-Path $root 'docs\img\captura-principal.png'))
$sw = 760; $sh = [int]($shot.Height * $sw / $shot.Width); $sx = 640; $sy = 118
for ($i = 0; $i -lt 18; $i++) {
    $sp = Rounded ($sx - $i + 10) ($sy - $i + 18) ($sw + 2 * $i) ($sh + 2 * $i) (18 + $i)
    $sb = New-Object System.Drawing.SolidBrush (C 0 0 0 7); $g.FillPath($sb, $sp)
}
$clip = Rounded $sx $sy $sw $sh 16
$g.SetClip($clip); $g.DrawImage($shot, $sx, $sy, $sw, $sh); $g.ResetClip()
$g.DrawPath((New-Object System.Drawing.Pen (C 255 255 255 40), 1.5), $clip)
$shot.Dispose()

# Logo y nombre
$icoBytes = [IO.File]::ReadAllBytes((Join-Path $root 'docs\img\icono.png'))
$icon = [System.Drawing.Image]::FromStream((New-Object IO.MemoryStream (, $icoBytes)))
$g.DrawImage($icon, 72, 92, 96, 96)
$white = New-Object System.Drawing.SolidBrush (C 233 237 239)
$muted = New-Object System.Drawing.SolidBrush (C 160 172 182)
$g.DrawString('ChatLite', (New-Object System.Drawing.Font 'Segoe UI Semibold', 50), $white, 182, 98)

# Frase principal
$fontTag = New-Object System.Drawing.Font 'Segoe UI Semibold', 30
$g.DrawString("Todas tus cuentas de`nWhatsApp en una sola`nventana.", $fontTag, $white, 70, 226)

# Beneficios
$fontItem = New-Object System.Drawing.Font 'Segoe UI', 19
$items = @(
    @{ t = 'Rápida y liviana'; c = (C 0 168 132) },
    @{ t = 'Varias cuentas a la vez'; c = (C 99 102 241) },
    @{ t = 'Respuestas sugeridas con IA'; c = (C 167 139 250) }
)
$y = 420
foreach ($it in $items) {
    $g.FillEllipse((New-Object System.Drawing.SolidBrush $it.c), 76, $y + 11, 13, 13)
    $g.DrawString($it.t, $fontItem, $white, 100, $y)
    $y += 42
}

# Pie
$g.DrawString('Gratis  ·  Código abierto  ·  Para Windows', (New-Object System.Drawing.Font 'Segoe UI', 15), $muted, 72, 568)

$g.Dispose()
$out = Join-Path $root 'docs\img\social-preview.png'
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
"Imagen generada: $out"
