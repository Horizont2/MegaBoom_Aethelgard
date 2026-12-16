# Prepares the store-shot clips for the Steam "About This Game" section.
#
# Takes every clip_*.mp4 that Tools > Hollow Siege > Store Shots wrote and makes
# a copy that fits Steam's rules for description media: at most 12 seconds,
# well under 5 MB (about 1.5 MB, so eight clips and the banners stay under the
# page's 15 MB), 1170 px wide, H.264 with BT.709 colour, no sound.
#
# Usage (Windows): right-click this file > "Run with PowerShell".
#   Without arguments it takes the newest folder in <project>/StoreShots/.
#   -Source "<folder>"  to choose a folder.
#   -Gif                to also write GIFs (616 px, 12 fps). GIFs are many times
#                       larger than MP4 for the same clip; Steam animates MP4 in
#                       the description just the same, so MP4 is the one to use.
#
# Needs ffmpeg on the PATH. If it is missing: winget install Gyan.FFmpeg
param([string]$Source = "", [switch]$Gif)

$ErrorActionPreference = "Stop"
$project = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$shots = Join-Path $project "StoreShots"

if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) {
    Write-Host "ffmpeg was not found. Install it with:  winget install Gyan.FFmpeg  and open a new PowerShell window." -ForegroundColor Red
    Read-Host "Press Enter to close"; exit 1
}
if (-not $Source) {
    if (-not (Test-Path $shots)) { Write-Host "No StoreShots folder yet. Run Tools > Hollow Siege > Store Shots first." -ForegroundColor Red; Read-Host "Press Enter to close"; exit 1 }
    $Source = (Get-ChildItem $shots -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
}
$out = Join-Path $Source "steam"
New-Item -ItemType Directory -Force $out | Out-Null
Write-Host "Clips from: $Source"
Write-Host "Steam copies to: $out`n"

$total = 0
foreach ($f in Get-ChildItem $Source -Filter "clip_*.mp4") {
    $dst = Join-Path $out $f.Name
    & ffmpeg -y -loglevel error -i $f.FullName -t 12 -an `
        -vf "scale=1170:-2:flags=lanczos" `
        -c:v libx264 -preset slow -profile:v high -b:v 900k -maxrate 1200k -bufsize 2400k `
        -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 `
        -movflags +faststart $dst
    $mb = [math]::Round((Get-Item $dst).Length / 1MB, 2)
    $total += (Get-Item $dst).Length
    $flag = if ($mb -gt 5) { "  <-- over 5 MB, Steam will refuse it" } else { "" }
    Write-Host ("{0,-28} {1,6} MB{2}" -f $f.Name, $mb, $flag)

    if ($Gif) {
        $g = [System.IO.Path]::ChangeExtension($dst, ".gif")
        & ffmpeg -y -loglevel error -i $f.FullName -t 12 `
            -vf "fps=12,scale=616:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=128:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle" $g
        $gmb = [math]::Round((Get-Item $g).Length / 1MB, 2)
        $gflag = if ($gmb -gt 5) { "  <-- over 5 MB, use the MP4" } else { "" }
        Write-Host ("{0,-28} {1,6} MB{2}" -f ([System.IO.Path]::GetFileName($g)), $gmb, $gflag)
    }
}
Write-Host ("`nAll MP4 clips together: {0} MB (with the seven banners, keep the page under 15 MB)" -f [math]::Round($total / 1MB, 2))
Read-Host "`nDone. Press Enter to close"
