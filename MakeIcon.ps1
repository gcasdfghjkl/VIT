$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$image=[Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'VIT.xaml')))
$sizes=16,20,24,32,40,48,64,96,128,256
$frames=@()
foreach($size in $sizes){
    $visual=[Windows.Media.DrawingVisual]::new()
    $dc=$visual.RenderOpen()
    $dc.DrawImage($image,[Windows.Rect]::new(0,0,$size,$size))
    $dc.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.MemoryStream]::new()
    try {$png.Save($stream);$frames+=,($stream.ToArray())} finally {$stream.Dispose()}
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'VIT.ico')))
try {
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Length)
    $offset=6+16*$sizes.Length
    for($i=0;$i -lt $sizes.Length;$i++){
        $writer.Write([byte]($sizes[$i]%256));$writer.Write([byte]($sizes[$i]%256))
        $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([int]$frames[$i].Length);$writer.Write([int]$offset)
        $offset+=$frames[$i].Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame)}
} finally {$writer.Dispose()}
