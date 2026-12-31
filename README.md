# Dynamic Wallpaper

Video and web wallpapers for Windows 11, written in C#.
It is an early version that has not yet been tried on a personal PC.

## Set it up
1. Open the **Actions** tab, choose the newest green "Windows build" run, and download **DynamicWallpaper**
   (you need to be signed in to GitHub). Unzip it somewhere permanent.
2. Get mpv (the video player, version 0.39 or newer) from https://mpv.io/installation/ and copy `mpv.exe`
   and the files next to it into the `mpv` folder. Web wallpapers work without this.
3. Double-click **Test desktop.bat**. Each monitor should turn a solid colour with your icons still on top.
4. Run **DynamicWallpaper.exe**. It lives near the clock; double-click its icon for settings.

Windows may warn that the app is unrecognised because it is not signed.

## What it does
- A video, picture or web page behind your icons, chosen per monitor.
- Pauses when windows or games cover the screen, when the PC is locked, or on battery.
- A WinUI 3 settings window.

## Limits
- Web wallpapers cannot react to the mouse or to music.
- Scripts in web pages are off unless you turn them on. Give each web wallpaper its own folder,
  and only run pages you trust: the internet block is not a full sandbox when scripts are on.
- Starting a video may briefly take keyboard focus. Monitor choices may swap if Windows renumbers monitors.

## If something goes wrong
Send `dynamicwallpaper.log` from `%LOCALAPPDATA%\DynamicWallpaper`.

## Build
Needs the .NET 10 SDK on Windows. See `.github/workflows/windows.yml` for the exact commands.
The settings program is not in the solution file because WinUI 3 only builds on Windows.
