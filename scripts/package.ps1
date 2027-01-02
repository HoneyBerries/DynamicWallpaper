# Adds the files that sit next to the programs, and the video player.
$ErrorActionPreference = 'Stop'
$dist = "dist/DynamicWallpaper"
Copy-Item README.md, LICENSE $dist
Set-Content "$dist/Test desktop.bat" "@echo off`r`nstart `"`" `"%~dp0DynamicWallpaper.exe`" --test" -Encoding ascii

# mpv's own Windows build. To update it, change the version and the hash (SHA-256 of the zip) together.
$version = '0.42.0'
$hash = '8dd69cbab079086765fa5d873c09513b2834b85d146c1301718a757e8c0595ef'
$zip = "dist/mpv.zip"
Invoke-WebRequest "https://github.com/mpv-player/mpv/releases/download/v$version/mpv-v$version-x86_64-pc-windows-msvc.zip" -OutFile $zip -MaximumRetryCount 5 -RetryIntervalSec 10
if ((Get-FileHash $zip).Hash -ne $hash) { throw "The mpv download is not the expected file" }
Expand-Archive $zip dist/mpv -Force
New-Item -ItemType Directory -Force "$dist/mpv" | Out-Null
Copy-Item dist/mpv/mpv.exe, dist/mpv/vulkan-1.dll "$dist/mpv"
Set-Content "$dist/mpv/About mpv.txt" @"
mpv $version plays the wallpapers. It is a separate program by the mpv project, https://mpv.io, unchanged.
Its licence is the GNU General Public License, version 2 or later; version 3 is in the LICENSE file one folder up.
Source code: https://github.com/mpv-player/mpv/tree/v$version
"@
