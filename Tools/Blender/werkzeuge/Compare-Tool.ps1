# Acceptance sheets for one tool from its Unity review renders: Abnahme/<Folder>/Vergleich_<view>.png
#   powershell -File Compare-Tool.ps1 -Folder 00_Handbohrer -Name HandDrill
# Expects Abnahme/<Folder>/unity/<Name>_<view>.png (ToolReviewRender.RenderTool) and the references in
# Werkzeuge/bilder_neu/<Folder>_<view>.png.
param(
    [Parameter(Mandatory = $true)][string]$Folder,
    [Parameter(Mandatory = $true)][string]$Name,
    [string]$Root = "E:\Planet_Miner\Planet_Harvester_Projekt\Werkzeuge"
)
$views = "1_vorne-schraeg", "2_seite", "3_hinten-oben"
$label = $Folder -replace "^(\d\d)_", '$1 '
foreach ($v in $views) {
    $ref = Join-Path $Root "bilder_neu\$($Folder)_$v.png"
    $ren = Join-Path $Root "Abnahme\$Folder\unity\$($Name)_$v.png"
    $out = Join-Path $Root "Abnahme\$Folder\Vergleich_$v.png"
    & powershell -NoProfile -File (Join-Path $PSScriptRoot "Compare-Views.ps1") -Reference $ref -Render $ren -Out $out -Label "$label - $v (Unity)"
}
