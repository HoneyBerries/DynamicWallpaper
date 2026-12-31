# Adds the files that sit next to the programs.
$dist = "dist/DynamicWallpaper"
Copy-Item README.md $dist
Copy-Item samples $dist -Recurse -Force
New-Item -ItemType Directory -Force "$dist/mpv" | Out-Null
Set-Content "$dist/mpv/PUT MPV HERE (optional).txt" "For more formats, put mpv.exe (version 0.39 or newer, from https://mpv.io/installation/) in this folder."
Set-Content "$dist/Test desktop.bat" "@echo off`r`nstart `"`" `"%~dp0DynamicWallpaper.exe`" --test" -Encoding ascii
