Add-Type -AssemblyName System.Drawing
$iconPath = Join-Path $PSScriptRoot '..\Assets\AutoTyper.ico'
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($iconPath)) | Out-Null
$images = @()
foreach ($size in @(16, 32, 48, 64, 128, 256)) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.ScaleTransform($size / 24.0, $size / 24.0)
    # The supplied SVG uses black outlines. A light backing keeps Windows icons
    # readable on both dark and light taskbars while retaining the exact symbol.
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255,22,138,192),1.91)
    [xml]$svg = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Assets/AutoTyper.svg') -Raw
    $culture = [Globalization.CultureInfo]::InvariantCulture
    function Number($value) { [float]::Parse($value, $culture) }
    foreach ($node in $svg.DocumentElement.ChildNodes) {
        switch ($node.LocalName) {
            'line' { $graphics.DrawLine($pen,(Number $node.x1),(Number $node.y1),(Number $node.x2),(Number $node.y2)) }
            'polyline' {
                $values=$node.points -split '[ ,]+'; $points=[Collections.Generic.List[System.Drawing.PointF]]::new()
                for($i=0;$i -lt $values.Length;$i+=2) { $points.Add([System.Drawing.PointF]::new((Number $values[$i]),(Number $values[$i+1]))) }
                $graphics.DrawLines($pen,$points.ToArray())
            }
            'rect' {
                $x=Number $node.x; $y=Number $node.y; $w=Number $node.width; $h=Number $node.height; $d=2*(Number $node.rx)
                $shape=[System.Drawing.Drawing2D.GraphicsPath]::new()
                $shape.AddArc($x,$y,$d,$d,180,90); $shape.AddArc($x+$w-$d,$y,$d,$d,270,90)
                $shape.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90); $shape.AddArc($x,$y+$h-$d,$d,$d,90,90)
                $shape.CloseFigure(); $graphics.DrawPath($pen,$shape); $shape.Dispose()
            }
        }
    }
    $memory = [System.IO.MemoryStream]::new()
    $bitmap.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += ,@($size, $memory.ToArray())
    $memory.Dispose()
    $pen.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
}
$stream = [System.IO.File]::Create($iconPath)
$writer = [System.IO.BinaryWriter]::new($stream)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($entry in $images) {
        $dimension = if ($entry[0] -eq 256) { 0 } else { $entry[0] }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$entry[1].Length)
        $writer.Write([uint32]$offset)
        $offset += $entry[1].Length
    }
    foreach ($entry in $images) { $writer.Write([byte[]]$entry[1]) }
} finally {
    $writer.Dispose()
    $stream.Dispose()
}

Copy-Item -LiteralPath $iconPath -Destination (Join-Path $PSScriptRoot "../native/resources/AutoTyperCompact.ico") -Force
