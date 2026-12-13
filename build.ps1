$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$binDir = Join-Path $root "bin"
$assetsDir = Join-Path $root "assets"

New-Item -ItemType Directory -Force -Path $binDir, $assetsDir | Out-Null

$icoPath = Join-Path $assetsDir "app.ico"
Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [Math]::Max(1.0, [float]($size * 0.05))
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, [float]($size - $pad * 2), [float]($size - $pad * 2))
    $r = [float]($size * 0.22)
    $d = $r * 2
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 9, 9, 11))
    $borderW = [Math]::Max(1.0, [float]($size * 0.055))
    $border = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 250, 250, 250), $borderW)
    $g.FillPath($bg, $path)
    $g.DrawPath($border, $path)

    $stroke = [Math]::Max(1.4, [float]($size * 0.08))
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 250, 250, 250), $stroke)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $lx1 = [float]($size * 0.36); $lx2 = [float]($size * 0.20)
    $rx1 = [float]($size * 0.64); $rx2 = [float]($size * 0.80)
    $ty = [float]($size * 0.30); $my = [float]($size * 0.50); $by = [float]($size * 0.70)

    $g.DrawLines($pen, [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF($lx1, $ty)),
        (New-Object System.Drawing.PointF($lx2, $my)),
        (New-Object System.Drawing.PointF($lx1, $by))
    ))
    $g.DrawLines($pen, [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF($rx1, $ty)),
        (New-Object System.Drawing.PointF($rx2, $my)),
        (New-Object System.Drawing.PointF($rx1, $by))
    ))

    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 161, 161, 170))
    $dotSize = [float]($size * 0.16)
    $dotPos = [float](($size - $dotSize) / 2.0)
    $g.FillEllipse($dotBrush, $dotPos, $dotPos, $dotSize, $dotSize)

    $dotBrush.Dispose(); $pen.Dispose(); $border.Dispose(); $bg.Dispose(); $path.Dispose(); $g.Dispose()
    return $bmp
}

function Convert-BitmapToDibEntry([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $andStride = [int]([Math]::Floor(($w + 31) / 32) * 4)
    $xorSize = $w * $h * 4
    $andSize = $andStride * $h

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    $bw.Write([uint32]40)
    $bw.Write([int32]$w)
    $bw.Write([int32]($h * 2))
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]0)
    $bw.Write([uint32]($xorSize + $andSize))
    $bw.Write([int32]0)
    $bw.Write([int32]0)
    $bw.Write([uint32]0)
    $bw.Write([uint32]0)

    $andMask = New-Object byte[] $andSize
    for ($y = $h - 1; $y -ge 0; $y--) {
        $maskRow = ($h - 1 - $y) * $andStride
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B)
            $bw.Write([byte]$c.G)
            $bw.Write([byte]$c.R)
            $bw.Write([byte]$c.A)
            if ($c.A -lt 128) {
                $byteIdx = $maskRow + [int]([Math]::Floor($x / 8))
                $bitIdx = 7 - ($x % 8)
                $andMask[$byteIdx] = $andMask[$byteIdx] -bor (1 -shl $bitIdx)
            }
        }
    }
    $bw.Write($andMask)
    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Dispose(); $ms.Dispose()
    return $bytes
}

function Convert-BitmapToPngEntry([System.Drawing.Bitmap]$bmp) {
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose()
    return $bytes
}

$entries = @()
foreach ($s in @(16, 32, 48, 64)) {
    $bmp = New-IconBitmap $s
    $entries += ,@($s, (Convert-BitmapToDibEntry $bmp))
    $bmp.Dispose()
}
$bmp256 = New-IconBitmap 256
$entries += ,@(256, (Convert-BitmapToPngEntry $bmp256))
$bmp256.Dispose()

$icoStream = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($icoStream)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$entries.Count)

$offset = 6 + 16 * $entries.Count
foreach ($item in $entries) {
    $sz = $item[0]
    $data = $item[1]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte)
    $bw.Write($dimByte)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}
foreach ($item in $entries) {
    $bw.Write([byte[]]$item[1])
}
$bw.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $icoStream.ToArray())
$bw.Dispose(); $icoStream.Dispose()

$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fx "WPF"
$csc = Join-Path $fx "csc.exe"
$outExe = Join-Path $binDir "SnapTap_h1karu4.exe"
$manifestPath = Join-Path $assetsDir "app.manifest"

$sources = Get-ChildItem -Path $srcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/utf8output",
    "/win32icon:`"$icoPath`"",
    "/win32manifest:`"$manifestPath`"",
    "/out:`"$outExe`"",
    "/r:`"$wpf\PresentationFramework.dll`"",
    "/r:`"$wpf\PresentationCore.dll`"",
    "/r:`"$wpf\WindowsBase.dll`"",
    "/r:`"$fx\System.Xaml.dll`"",
    "/r:`"$fx\System.Windows.Forms.dll`"",
    "/r:`"$fx\System.Drawing.dll`"",
    "/r:`"$fx\System.Runtime.Serialization.dll`"",
    "/r:`"$fx\System.Xml.dll`""
) + ($sources | ForEach-Object { "`"$_`"" })

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

Write-Host "Built: $outExe"
Get-Item $outExe | Select-Object Name, Length, LastWriteTime
