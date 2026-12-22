$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$target = Join-Path $root "third_party\ffmpeg\win-x64"

if (Get-ChildItem -Path $target -Filter "avcodec-*.dll" -ErrorAction SilentlyContinue) {
    Write-Host "FFmpeg is already in $target"
    exit 0
}

if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) {
    throw "WSL is needed to build FFmpeg. Install it with: wsl --install"
}

$drive = $root.Path.Substring(0, 1).ToLower()
$path = "/mnt/$drive" + $root.Path.Substring(2).Replace("\", "/")
wsl bash -lc "cd '$path' && bash scripts/linux/build-ffmpeg.sh windows"
if ($LASTEXITCODE -ne 0) { throw "Building FFmpeg failed." }
Write-Host "FFmpeg is ready in $target"
