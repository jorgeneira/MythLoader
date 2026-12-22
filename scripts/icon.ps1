# Run with pwsh -STA on Windows to rebuild the embedded multi-resolution icon.
using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
function New-Gradient([string]$top, [string]$bottom) {
    [LinearGradientBrush]::new([ColorConverter]::ConvertFromString($top),
        [ColorConverter]::ConvertFromString($bottom), 90)
}

# Use the editor's M and four-point star as a single silhouette at shell sizes.
# Keep the largest raster for high-DPI WPF headers.
$sizes = 256, 128, 96, 64, 48, 40, 32, 24, 20, 16
$frames = foreach ($size in $sizes) {
    $visual = [DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([ScaleTransform]::new($size / 64, $size / 64))
    $dc.DrawRoundedRectangle((New-Gradient '#376178' '#091B30'), $null, [Rect]::new(1,1,62,62), 14, 14)
    $dc.DrawRoundedRectangle((New-Gradient '#183C53' '#0A2037'), $null, [Rect]::new(2,2,60,60), 13, 13)
    $dc.DrawGeometry((New-Gradient '#FFE4A8' '#EBA450'), $null,
        [Geometry]::Parse('M10,51 L10,18 17,14 32,35 47,14 54,18 54,51 46,47 46,29 32,49 18,29 18,47 Z'))
    $dc.DrawGeometry((New-Gradient '#C5FFEC' '#59DEBD'), $null,
        [Geometry]::Parse('M32,7 Q33.6,15.4 42,17 Q33.6,18.6 32,27 Q30.4,18.6 22,17 Q30.4,15.4 32,7 Z'))
    $dc.Pop()
    $dc.Close()
    $bitmap = [RenderTargetBitmap]::new($size, $size, 96, 96, [PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [PngBitmapEncoder]::new()
    $encoder.Frames.Add([BitmapFrame]::Create($bitmap))
    $memory = [IO.MemoryStream]::new()
    $encoder.Save($memory)
    ,$memory.ToArray()
    $memory.Dispose()
}
$path = Join-Path $PSScriptRoot '../src/MythLoader.Desktop/MythLoader.ico'
[IO.File]::WriteAllBytes([IO.Path]::ChangeExtension($path, '.png'), $frames[0])
$writer = [IO.BinaryWriter]::new([IO.File]::Create($path))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = [byte]($sizes[$i] % 256)
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$frames[$i].Length)
        $writer.Write([int]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose() }
