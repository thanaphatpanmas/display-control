# Regenerates assets\DisplayControl.ico (the exe and installer icon) with the same monitor design as the tray icon.
# Run once after changing the design; the .ico is committed so normal builds don't need this script.
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($size in $sizes) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.Clear([System.Drawing.Color]::Transparent)

    # Same design as TrayIcons.DrawAppIcon: a monitor whose screen is half lit, on a rounded dark tile.
    $rounded = {
        param($x, $y, $w, $h, $r)
        $d = [Math]::Min(2 * $r, [Math]::Min($w, $h))
        $p = New-Object System.Drawing.Drawing2D.GraphicsPath
        $p.AddArc($x, $y, $d, $d, 180, 90)
        $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
        $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
        $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
        $p.CloseFigure()
        , $p
    }
    $tile = & $rounded 0 0 $size $size ([Math]::Max(2, $size * 0.18))
    $graphics.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(48, 48, 48))), $tile)

    $white = [System.Drawing.Color]::White
    $pen = New-Object System.Drawing.Pen $white, ([Math]::Max(1.5, $size / 11))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $left = $size * 0.16; $top = $size * 0.2; $width = $size * 0.68; $height = $size * 0.46
    $screen = & $rounded $left $top $width $height ([Math]::Max(1, $size * 0.06))
    $graphics.SetClip($screen)
    $graphics.FillRectangle((New-Object System.Drawing.SolidBrush $white), $size / 2, $top, $left + $width - $size / 2, $height)
    $graphics.ResetClip()
    $graphics.DrawPath($pen, $screen)
    $neckBottom = $size * 0.79
    $graphics.DrawLine($pen, $size / 2, $top + $height, $size / 2, $neckBottom)
    $graphics.DrawLine($pen, $size * 0.34, $neckBottom, $size * 0.66, $neckBottom)

    $graphics.Dispose()
    $stream = New-Object System.IO.MemoryStream
    if ($size -ge 256) {
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    } else {
        # Small sizes as 32-bit DIBs: every reader (including System.Drawing.Icon) understands them.
        $dib = New-Object System.IO.BinaryWriter $stream
        $maskStride = [int]([Math]::Ceiling($size / 32.0) * 4)
        $dib.Write([UInt32]40); $dib.Write([Int32]$size); $dib.Write([Int32]($size * 2))
        $dib.Write([UInt16]1); $dib.Write([UInt16]32); $dib.Write([UInt32]0)
        $dib.Write([UInt32]($size * $size * 4 + $maskStride * $size))
        $dib.Write([Int32]0); $dib.Write([Int32]0); $dib.Write([UInt32]0); $dib.Write([UInt32]0)
        for ($y = $size - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $size; $x++) {
                $c = $bitmap.GetPixel($x, $y)
                $dib.Write([byte]$c.B); $dib.Write([byte]$c.G); $dib.Write([byte]$c.R); $dib.Write([byte]$c.A)
            }
        }
        $dib.Write((New-Object byte[] ($maskStride * $size)))
        $dib.Flush()
    }
    $bitmap.Dispose()
    , $stream.ToArray()
}

# ICO container: header, one directory entry per size, then the image bytes (PNG for 256 px, DIB otherwise).
$output = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $output
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dimension = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
    $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([UInt16]1); $writer.Write([UInt16]32)
    $writer.Write([UInt32]$images[$i].Length); $writer.Write([UInt32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
$writer.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'DisplayControl.ico'), $output.ToArray())
Write-Host "Wrote $(Join-Path $PSScriptRoot 'DisplayControl.ico')"
