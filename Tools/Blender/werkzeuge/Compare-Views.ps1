# Side-by-side review sheet: reference view (left) and render (right), one row per view.
#   powershell -File Compare-Views.ps1 -Reference <png> -Render <png> -Out <png> [-Label "05 Doppelrotor · vorne"]
param(
    [Parameter(Mandatory = $true)][string]$Reference,
    [Parameter(Mandatory = $true)][string]$Render,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Label = "",
    [int]$Width = 900
)
Add-Type -AssemblyName System.Drawing
$ref = [System.Drawing.Image]::FromFile((Resolve-Path $Reference))
$ren = [System.Drawing.Image]::FromFile((Resolve-Path $Render))
try {
    $h = [int]($Width * $ref.Height / $ref.Width)
    $head = 40
    $sheet = New-Object System.Drawing.Bitmap (2 * $Width + 12), ($h + $head)
    $g = [System.Drawing.Graphics]::FromImage($sheet)
    $g.Clear([System.Drawing.Color]::FromArgb(18, 20, 28))
    $g.InterpolationMode = 'HighQualityBicubic'
    $font = New-Object System.Drawing.Font("Segoe UI", 14, [System.Drawing.FontStyle]::Bold)
    $g.DrawString("Referenz  $Label", $font, [System.Drawing.Brushes]::White, 10, 8)
    $g.DrawString("Render", $font, [System.Drawing.Brushes]::White, ($Width + 22), 8)
    $g.DrawImage($ref, 0, $head, $Width, $h)
    $rh = [int]($Width * $ren.Height / $ren.Width)
    $g.DrawImage($ren, ($Width + 12), ($head + [int](($h - $rh) / 2)), $Width, $rh)
    $dir = Split-Path $Out
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
    $sheet.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $sheet.Dispose()
} finally { $ref.Dispose(); $ren.Dispose() }
