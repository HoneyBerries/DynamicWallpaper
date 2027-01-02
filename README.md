# Dynamic Wallpaper

Video and picture wallpapers for Windows 11, written in C#.
It is an early version: it is tested automatically on Windows build machines, but has not yet been tried
on a personal PC with a graphics card or with several monitors.

## Set it up
1. Download the zip from the **Releases** page. If there is no release yet, open the **Actions** tab, choose
   the newest green "Windows build" run, and download **DynamicWallpaper** (you need to be signed in to
   GitHub). Unzip it somewhere permanent.
2. Double-click **DynamicWallpaper.exe**. The settings window opens.
3. Press **Add files**, pick a video or picture, and press **Set as wallpaper**.

Windows may warn that the app is unrecognised because it is not signed.

Nothing else needs installing. The download includes [mpv](https://mpv.io), the separate program that plays the
wallpapers; keep the `mpv` folder next to `DynamicWallpaper.exe`.

## What it does
- A video, GIF or picture behind your icons: per monitor, or one stretched across all.
- A playlist that changes the wallpaper on a timer, fading from one to the next.
- A different wallpaper at night, between times you choose.
- Changing the wallpaper straight from the icon's menu.
- Silent unless you want sound: each wallpaper has its own volume, off to begin with, and **Mute** in the
  icon's menu silences everything.
- Pauses when windows or games cover the screen, when the PC is locked, on battery, on remote desktop,
  or while programs you choose are running.
- Light and dark settings window (WinUI 3), an icon near the clock, and keyboard shortcuts:
  Ctrl+Alt+Shift+**P** pause, **M** mute, **N** next.
- "Set as Dynamic Wallpaper" in File Explorer's right-click menu (turn it on under General;
  on Windows 11 it is under "Show more options").

Choosing a wallpaper for all monitors turns the playlist off, and the night wallpaper too if it is night.

## Command line
These control the running copy, or start it:

```
DynamicWallpaper.exe --set "C:\Videos\clip.mp4" [--monitor 2]
DynamicWallpaper.exe --pause | --resume | --toggle | --mute | --unmute | --next | --quit
```

## Limits
- Monitor choices may swap if Windows renumbers monitors.

## If something goes wrong
**Test desktop.bat** shows a plain colour on each monitor, behind your icons, to check the basic trick
works on your PC. Then send `dynamicwallpaper.log` from `%LOCALAPPDATA%\DynamicWallpaper`
("Open log folder" in the icon's menu).

## Publish a release
Raise `<Version>` in `Directory.Build.props` and push to `main`: once the Windows tests pass, that version is
published. Or, in the **Actions** tab, choose **Publish release**, **Run workflow**, and type a version
(without the `v`) to publish the newest build that passed.

## Build
Needs the .NET 10 SDK on Windows. See `.github/workflows/windows.yml` for the exact commands.
The settings program is not in the solution file because WinUI 3 only builds on Windows.
