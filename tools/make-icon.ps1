Add-Type -AssemblyName System.Drawing

$assets = Join-Path $PSScriptRoot '..\src\YFTPd.App\Assets'
New-Item -ItemType Directory -Path $assets -Force | Out-Null

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

$size = 256
$bitmap = New-Object System.Drawing.Bitmap $size, $size
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$graphics.Clear([System.Drawing.Color]::Transparent)

$background = New-RoundedPath 6 6 244 244 58
$gradient = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point 0, 0),
    (New-Object System.Drawing.Point 256, 256),
    [System.Drawing.Color]::FromArgb(255, 59, 130, 246),
    [System.Drawing.Color]::FromArgb(255, 29, 78, 216))
$graphics.FillPath($gradient, $background)

# Sombra suave de la carpeta
$shadow = New-RoundedPath 46 82 164 98 20
$shadowBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(45, 0, 0, 0))
$graphics.FillPath($shadowBrush, $shadow)

# Pestaña y cuerpo de la carpeta
$tab = New-RoundedPath 56 68 86 38 13
$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$graphics.FillPath($white, $tab)
$body = New-RoundedPath 44 86 168 96 20
$graphics.FillPath($white, $body)

# Marca de archivo y flecha de subida
$page = New-RoundedPath 91 104 74 62 10
$blue = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 29, 78, 216))
$graphics.FillPath($blue, $page)

$arrow = New-Object System.Drawing.Drawing2D.GraphicsPath
$arrow.AddPolygon(@(
    (New-Object System.Drawing.Point 128, 111),
    (New-Object System.Drawing.Point 146, 130),
    (New-Object System.Drawing.Point 136, 130),
    (New-Object System.Drawing.Point 136, 148),
    (New-Object System.Drawing.Point 120, 148),
    (New-Object System.Drawing.Point 120, 130),
    (New-Object System.Drawing.Point 110, 130)
))
$graphics.FillPath($white, $arrow)

# Indicador de estado
$dot = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 74, 222, 128))
$graphics.FillEllipse($dot, 178, 154, 24, 24)
$ring = New-Object System.Drawing.Pen ([System.Drawing.Color]::White, 4)
$graphics.DrawEllipse($ring, 178, 154, 24, 24)

$pngPath = Join-Path $assets 'AppIcon.png'
$icoPath = Join-Path $assets 'AppIcon.ico'
$bitmap.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)

$hIcon = $bitmap.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$stream = [System.IO.File]::Create($icoPath)
$icon.Save($stream)
$stream.Close()
$icon.Dispose()

$graphics.Dispose()
$bitmap.Dispose()

Write-Output "Creados $pngPath y $icoPath"
