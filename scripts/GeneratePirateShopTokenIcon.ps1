Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase

$outputPath = Join-Path $PSScriptRoot '..\src\PoE2Companion.App\Assets\CaseItems\Fn_PirateShopToken.png'
$visual = [System.Windows.Media.DrawingVisual]::new()
$context = $visual.RenderOpen()
$center = [System.Windows.Point]::new(256, 256)
$gold = [System.Windows.Media.Brushes]::Gold
$white = [System.Windows.Media.Brushes]::White
$black = [System.Windows.Media.Brushes]::Black

$rim = [System.Windows.Media.LinearGradientBrush]::new(
    [System.Windows.Media.Color]::FromRgb(255, 224, 117),
    [System.Windows.Media.Color]::FromRgb(145, 82, 15), 45)
$face = [System.Windows.Media.RadialGradientBrush]::new(
    [System.Windows.Media.Color]::FromRgb(49, 108, 139),
    [System.Windows.Media.Color]::FromRgb(10, 23, 47))
$face.RadiusX = 1
$face.RadiusY = 1

$context.DrawEllipse($rim, [System.Windows.Media.Pen]::new($white, 5), $center, 222, 222)
$context.DrawEllipse($face, [System.Windows.Media.Pen]::new($gold, 8), $center, 196, 196)

# Crossed bones behind the skull
$context.DrawLine([System.Windows.Media.Pen]::new($gold, 18), [System.Windows.Point]::new(155, 153), [System.Windows.Point]::new(357, 355))
$context.DrawLine([System.Windows.Media.Pen]::new($gold, 18), [System.Windows.Point]::new(357, 153), [System.Windows.Point]::new(155, 355))
foreach ($point in @(@(155, 153), @(357, 355), @(357, 153), @(155, 355))) {
    $context.DrawEllipse($gold, $null, [System.Windows.Point]::new($point[0], $point[1]), 18, 18)
}

# Skull, bandana and face details
$context.DrawEllipse($white, $null, [System.Windows.Point]::new(256, 239), 82, 72)
$context.DrawRoundedRectangle($white, $null, [System.Windows.Rect]::new(200, 246, 112, 82), 18, 18)
$context.DrawEllipse($black, $null, [System.Windows.Point]::new(229, 234), 16, 20)
$context.DrawEllipse($black, $null, [System.Windows.Point]::new(283, 234), 16, 20)
$nose = [System.Windows.Media.StreamGeometry]::new()
$geometry = $nose.Open()
$geometry.BeginFigure([System.Windows.Point]::new(256, 251), $true, $true)
$geometry.LineTo([System.Windows.Point]::new(246, 270), $true, $false)
$geometry.LineTo([System.Windows.Point]::new(266, 270), $true, $false)
$geometry.Close()
$geometry.Dispose()
$context.DrawGeometry($black, $null, $nose)
$context.DrawLine([System.Windows.Media.Pen]::new([System.Windows.Media.Brushes]::DarkSlateGray, 7), [System.Windows.Point]::new(229, 296), [System.Windows.Point]::new(283, 296))
foreach ($x in @(241, 256, 271)) {
    $context.DrawLine([System.Windows.Media.Pen]::new([System.Windows.Media.Brushes]::DarkSlateGray, 4), [System.Windows.Point]::new($x, 296), [System.Windows.Point]::new($x, 314))
}
$context.DrawEllipse([System.Windows.Media.Brushes]::Crimson, $null, [System.Windows.Point]::new(256, 184), 55, 10)
$context.DrawLine([System.Windows.Media.Pen]::new($gold, 6), [System.Windows.Point]::new(256, 94), [System.Windows.Point]::new(256, 118))
$context.DrawLine([System.Windows.Media.Pen]::new($gold, 6), [System.Windows.Point]::new(244, 106), [System.Windows.Point]::new(268, 106))

$text = [System.Windows.Media.FormattedText]::new(
    'PIRATE SHOP', [Globalization.CultureInfo]::InvariantCulture,
    [System.Windows.FlowDirection]::LeftToRight,
    [System.Windows.Media.Typeface]::new('Segoe UI Semibold'), 24, $white, 96)
$context.DrawText($text, [System.Windows.Point]::new(256 - $text.Width / 2, 379))
$context.Close()

$bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new(512, 512, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
$bitmap.Render($visual)
$encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
$stream = [System.IO.File]::Create([System.IO.Path]::GetFullPath($outputPath))
try { $encoder.Save($stream) } finally { $stream.Dispose() }
