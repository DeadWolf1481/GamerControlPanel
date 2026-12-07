# Generates src/GamerControlPanel.App/Assets/app.ico (multi-size, PNG frames).
# Same design as the vector logo in MainWindow.xaml: blue rounded square with a white scope.
# Usage: powershell -ExecutionPolicy Bypass -File tools/make-icon.ps1
param(
    [string]$Output = (Join-Path $PSScriptRoot '..\src\GamerControlPanel.App\Assets\app.ico')
)

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconFrame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 32.0   # design grid is 32x32
    $rect = New-Object System.Drawing.RectangleF 0, 0, $size, $size
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x5A, 0x9B, 0xFF)), ([System.Drawing.Color]::FromArgb(255, 0x2F, 0x5F, 0xD6)), 45.0
    $path = New-RoundedRectPath 0 0 $size $size (8 * $s)
    $g.FillPath($brush, $path)

    $white = [System.Drawing.Brushes]::White
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.0, 2 * $s))
    $g.DrawEllipse($pen, 8.5 * $s, 8.5 * $s, 15 * $s, 15 * $s)
    $g.FillRectangle($white, 15 * $s, 4.5 * $s, 2 * $s, 7 * $s)
    $g.FillRectangle($white, 15 * $s, 20.5 * $s, 2 * $s, 7 * $s)
    $g.FillRectangle($white, 4.5 * $s, 15 * $s, 7 * $s, 2 * $s)
    $g.FillRectangle($white, 20.5 * $s, 15 * $s, 7 * $s, 2 * $s)
    $g.FillEllipse($white, 14.5 * $s, 14.5 * $s, 3 * $s, 3 * $s)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$frames = @()
foreach ($size in $sizes) { $frames += ,(New-IconFrame $size) }

New-Item -ItemType Directory -Force -Path (Split-Path $Output) | Out-Null
$stream = [System.IO.File]::Create($Output)
$writer = New-Object System.IO.BinaryWriter $stream
$writer.Write([UInt16]0)               # reserved
$writer.Write([UInt16]1)               # type: icon
$writer.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dim)          # width
    $writer.Write([byte]$dim)          # height
    $writer.Write([byte]0)             # palette
    $writer.Write([byte]0)             # reserved
    $writer.Write([UInt16]1)           # planes
    $writer.Write([UInt16]32)          # bits per pixel
    $writer.Write([UInt32]$frames[$i].Length)
    $writer.Write([UInt32]$offset)
    $offset += $frames[$i].Length
}
foreach ($frame in $frames) { $writer.Write($frame) }
$writer.Close()
Write-Output "Wrote $Output ($((Get-Item $Output).Length) bytes)"
