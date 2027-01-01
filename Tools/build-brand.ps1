# Regenerate the Windows assets from the provisional mark used by the landing page.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
$root = Split-Path $PSScriptRoot
[xml]$svg = Get-Content "$root/Landing/assets/hexoria.svg" -Raw
$media = [Windows.Media.BrushConverter]::new()
function New-HexoriaMark([int]$width, [int]$height, [double]$size, [string]$background, [double]$centre) {
    $drawing = [Windows.Media.DrawingVisual]::new()
    $dc = $drawing.RenderOpen()
    if ($background) {
        $dc.DrawRectangle($media.ConvertFromString($background),$null,[Windows.Rect]::new(0,0,$width,$height))
    }
    $dc.PushTransform([Windows.Media.TranslateTransform]::new(($width-$size)/2,$centre-$size/2))
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size/68,$size/68))
    $dc.PushTransform([Windows.Media.TranslateTransform]::new(2,0))
    foreach ($path in $svg.svg.path) {
        $brush = $null
        $pen = $null
        if ($path.fill) { $brush = $media.ConvertFromString($path.fill) }
        if ($path.stroke) {
            if ($size -le 32 -and $path.'stroke-width' -eq '.9') {continue}
            $stroke = [double]$path.'stroke-width'
            if ($size -le 32) { $stroke = 3.8 }
            $pen = [Windows.Media.Pen]::new($media.ConvertFromString($path.stroke),$stroke)
            $pen.LineJoin = 'Round'
        }
        $geo = [Windows.Media.Geometry]::Parse($path.d)
        $dc.DrawGeometry($brush,$pen,$geo)
    }
    $dc.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    return ,$stream.ToArray()
}
$sizes = 16,20,24,32,40,48,64,96,128,256
$stream = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($stream)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$sizes.Count)
$offset = 6 + 16*$sizes.Count
$frames = foreach ($n in $sizes) {
    $png = New-HexoriaMark $n $n $n '' ($n/2)
    $writer.Write([byte]($n%256))
    $writer.Write([byte]($n%256))
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$png.Length)
    $writer.Write([uint32]$offset)
    $offset += $png.Length
    ,$png
}
foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
[IO.File]::WriteAllBytes("$PSScriptRoot/Hexoria.ico",$stream.ToArray())
$writer.Dispose()
[IO.File]::WriteAllBytes("$root/Hexoria/Assets/Art/Textures/Hexoria.png",(New-HexoriaMark 512 512 512 '' 256))
[IO.File]::WriteAllBytes("$PSScriptRoot/SetupSide.png",(New-HexoriaMark 492 942 372 '#103b4b' 416))
[IO.File]::WriteAllBytes("$PSScriptRoot/SetupMark.png",(New-HexoriaMark 165 174 158 '#ffffff' 87))
