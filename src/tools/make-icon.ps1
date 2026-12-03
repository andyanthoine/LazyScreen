# Genere app.ico (256/64/48/32/24/16 px) pour LazyScreen : canape blanc "LS" sur fond bleu,
# avec relief, petits "z" de sieste et halo d'ecran derriere le canape.
# Usage : powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1 [-Png dossier]
param([string]$Png)
Add-Type -AssemblyName System.Drawing
$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'app.ico'
$C = [System.Drawing.Color]

function RR([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}
function B($c) { New-Object System.Drawing.SolidBrush $c }
function VGrad([single]$y, [single]$h, $c1, $c2) {
    $r = New-Object System.Drawing.RectangleF 0, $y, 10, ([Math]::Max(1, $h))
    New-Object System.Drawing.Drawing2D.LinearGradientBrush $r, $c1, $c2, 90
}
function Txt($g, [string]$t, $rect, $brush, [single]$size) {
    $f = New-Object System.Drawing.Font 'Segoe UI', $size, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $g.DrawString($t, $f, $brush, $rect, $sf)
}

function Draw($g, [single]$k) {
    $o = @{ shadow = $true; cushions = $true; gloss = $true; zz = $true; tv = $true }
    $s = 256 * $k
    # fond degrade + leger reflet en haut
    $rect = New-Object System.Drawing.RectangleF 0, 0, $s, $s
    $bg = RR (8*$k) (8*$k) (240*$k) (240*$k) (52*$k)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, $C::FromArgb(255, 104, 168, 255), $C::FromArgb(255, 38, 78, 196), 60
    $g.FillPath($grad, $bg)
    if ($o.gloss) {
        $g.SetClip($bg)
        $g.FillEllipse((B $C::FromArgb(34, 255, 255, 255)), (-60*$k), (-150*$k), (376*$k), (250*$k))
        $g.ResetClip()
    }
    if ($o.tv) {   # halo d'ecran derriere le canape
        $g.FillPath((B $C::FromArgb(60, 255, 255, 255)), (RR (58*$k) (34*$k) (140*$k) (40*$k) (8*$k)))
    }

    $x = 28*$k; $y = 74*$k; $w = 200*$k; $h = $w*0.62; $arm = $w*0.17
    if ($o.shadow) { $g.FillEllipse((B $C::FromArgb(60, 10, 20, 70)), ($x + 6*$k), ($y + $h*0.93), ($w - 12*$k), (18*$k)) }

    # dossier (degrade doux) + assise
    $backR = New-Object System.Drawing.RectangleF ($x + $arm*0.55), $y, ($w - $arm*1.1), ($h*0.62)
    $g.FillPath((VGrad $y ($h*0.62) $C::FromArgb(255, 238, 244, 255) $C::FromArgb(255, 212, 226, 255)), (RR $backR.X $backR.Y $backR.Width $backR.Height ($w*0.09)))
    $seatY = $y + $h*0.50; $seatH = $h*0.30
    $seatX = $x + $arm*0.7; $seatW = $w - $arm*1.4
    $g.FillPath((B $C::White), (RR $seatX $seatY $seatW $seatH ($w*0.05)))
    if ($o.cushions) {   # deux coussins : couture au milieu + ombre sous le dossier
        $pen = New-Object System.Drawing.Pen ($C::FromArgb(255, 200, 214, 240)), ([single](3*$k))
        $g.DrawLine($pen, ($seatX + $seatW/2), ($seatY + 4*$k), ($seatX + $seatW/2), ($seatY + $seatH - 5*$k))
        $g.FillRectangle((B $C::FromArgb(50, 40, 84, 200)), $seatX, $seatY, $seatW, (4*$k))
    }
    # accoudoirs (leger degrade pour le volume)
    foreach ($ax in @($x, ($x + $w - $arm))) {
        $g.FillPath((VGrad ($y + $h*0.30) ($h*0.56) $C::White $C::FromArgb(255, 226, 234, 250)), (RR $ax ($y + $h*0.30) $arm ($h*0.56) ($arm*0.45)))
    }
    # pieds
    $lw = $w*0.06; $lh = $h*0.15
    $legs = B $C::FromArgb(255, 22, 42, 120)
    $g.FillPath($legs, (RR ($x + $arm*0.35) ($y + $h*0.84) $lw $lh (2*$k)))
    $g.FillPath($legs, (RR ($x + $w - $arm*0.35 - $lw) ($y + $h*0.84) $lw $lh (2*$k)))

    # "LS" sur le dossier
    $txtR = New-Object System.Drawing.RectangleF $backR.X, ($backR.Y + 1*$k), $backR.Width, ($h*0.50)
    Txt $g 'LS' $txtR (B $C::FromArgb(255, 38, 78, 196)) (54*$k)

    if ($o.zz) {   # petits "z" de sieste, en haut a droite
        $zb = B $C::FromArgb(235, 255, 255, 255)
        Txt $g 'z' (New-Object System.Drawing.RectangleF (176*$k), (40*$k), (30*$k), (30*$k)) $zb (24*$k)
        Txt $g 'z' (New-Object System.Drawing.RectangleF (198*$k), (20*$k), (26*$k), (26*$k)) $zb (18*$k)
    }
    if ($o.lamp) {   # petite etoile / eclat "detente"
        $zb = B $C::FromArgb(230, 255, 214, 102)
        $g.FillEllipse($zb, (200*$k), (34*$k), (16*$k), (16*$k))
    }
}


function New-IconBitmap([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.PixelOffsetMode = 'HighQuality'
    $g.Clear($C::Transparent); Draw $g ($s / 256.0); $g.Dispose()
    return $bmp
}
function New-IconPng([int]$s) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = 256, 64, 48, 32, 24, 16
$images = @()
foreach ($s in $sizes) { $images += ,(New-IconPng $s) }

$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset)
    $offset += $len
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Close()
Write-Output "Icone creee : $out"

# PNG 256 px pour la page GitHub (optionnel)
if ($Png) { $b = New-IconBitmap 256; $b.Save((Join-Path $Png 'icon.png')); $b.Dispose(); Write-Output "PNG cree : $Png\icon.png" }
