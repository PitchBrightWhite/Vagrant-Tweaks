# Generates the edge-only vac barrier roof textures used by "Continuous vac roof".
# Source: Vanilla Gravship Expanded's Things/Structures/RoofVacBarrier.png (a 64x64 tile with an
# inward-fading gradient on all four sides). Each output keeps only the requested sides and adds
# rounded inner corners, so adjacent tiles join into one continuous outline.
#
# Mask bits: 1=N 2=E 4=S 8=W (border on that side)
#            16=NE 32=SE 64=SW 128=NW (inner corner; only valid when both adjacent sides have no border)
# Usage: powershell -File GenVacRoofTextures.ps1 -Source <RoofVacBarrier.png> -OutDir <folder>
param([Parameter(Mandatory)] [string]$Source, [Parameter(Mandatory)] [string]$OutDir)

Add-Type -AssemblyName System.Drawing
$src = [System.Drawing.Bitmap]::FromFile($Source)
$Width = $src.Width; $Height = $src.Height; $half = [int]($Width / 2)

# Cache source pixels
$px = New-Object 'int[,]' $Width, $Height
for ($x = 0; $x -lt $Width; $x++) { for ($y = 0; $y -lt $Height; $y++) { $px[$x, $y] = $src.GetPixel($x, $y).ToArgb() } }
$src.Dispose()

# 1-D profile (distance from edge -> ARGB), taken from the west edge on the middle row
$profile = @(); for ($d = 0; $d -lt $half; $d++) { $profile += $px[$d, $half] }

function Remap([int]$v, [bool]$lowOn, [bool]$highOn, [int]$size) {
    $mid = [int]($size / 2)
    if ($v -lt $mid) { if ($lowOn) { return $v } else { return $mid } }
    else { if ($highOn) { return $v } else { return $mid - 1 } }
}

function ProfileAlpha([double]$d) {
    if ($d -lt 0) { $d = 0 }
    $i = [math]::Floor($d); if ($i -ge $half - 1) { return 0.0 }
    $t = $d - $i
    $a0 = ([System.Drawing.Color]::FromArgb($profile[$i])).A
    $a1 = ([System.Drawing.Color]::FromArgb($profile[$i + 1])).A
    return (($a0 * (1 - $t)) + ($a1 * $t)) / 255.0
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$count = 0
for ($mask = 1; $mask -lt 256; $mask++) {
    $n = ($mask -band 1) -ne 0; $e = ($mask -band 2) -ne 0; $s = ($mask -band 4) -ne 0; $w = ($mask -band 8) -ne 0
    $ne = ($mask -band 16) -ne 0; $se = ($mask -band 32) -ne 0; $sw = ($mask -band 64) -ne 0; $nw = ($mask -band 128) -ne 0
    # Skip combinations that can't occur: a corner needs both of its sides open (no border).
    if ($ne -and ($n -or $e)) { continue }; if ($se -and ($s -or $e)) { continue }
    if ($sw -and ($s -or $w)) { continue }; if ($nw -and ($n -or $w)) { continue }

    $corners = @()
    if ($ne) { $corners += , @($Width, 0) }; if ($se) { $corners += , @($Width, $Height) }
    if ($sw) { $corners += , @(0, $Height) }; if ($nw) { $corners += , @(0, 0) }

    $bmp = New-Object System.Drawing.Bitmap $Width, $Height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($x = 0; $x -lt $Width; $x++) {
        for ($y = 0; $y -lt $Height; $y++) {
            # Image row 0 is north.
            $sx = Remap $x $w $e $Width; $sy = Remap $y $n $s $Height
            $argb = $px[$sx, $sy]
            $c = [System.Drawing.Color]::FromArgb($argb)
            $a = $c.A / 255.0; $r = $c.R; $g = $c.G; $b = $c.B
            foreach ($pt in $corners) {
                $dx = ($x + 0.5) - $pt[0]; $dy = ($y + 0.5) - $pt[1]
                $ca = ProfileAlpha ([math]::Sqrt($dx * $dx + $dy * $dy) - 0.5)
                if ($ca -gt 0) {
                    if ($a -le 0) { $pc = [System.Drawing.Color]::FromArgb($profile[0]); $r = $pc.R; $g = $pc.G; $b = $pc.B }
                    $a = 1 - (1 - $a) * (1 - $ca)
                }
            }
            $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb([int][math]::Round($a * 255), $r, $g, $b))
        }
    }
    $bmp.Save((Join-Path $OutDir ("VacRoof_{0}.png" -f $mask)), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose(); $count++
}
"Generated $count textures in $OutDir"
