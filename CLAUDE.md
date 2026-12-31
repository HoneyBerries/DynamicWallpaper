# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Dynamic Wallpaper: video and web wallpapers behind the desktop icons on Windows 11, in the style of
Lively Wallpaper.

## Owner's requirements

- C# only, **no JavaScript** (no script injection into pages either). Claude writes all the code.
- Settings UI is WinUI 3. Keep the code organised: one job per folder and file.
- Light and dark themes must both render with readable text and matching colours.
- Commits go straight to `master`.

## Commands

```bash
dotnet build -c Release                      # Core, tray app, web player, tests (works on Linux too)
dotnet test -c Release
dotnet test -c Release --filter "FullyQualifiedName~PlaylistTests"   # one class or test
```

`DynamicWallpaper.Settings` (WinUI 3) builds only on Windows, so it is deliberately left out of
`DynamicWallpaper.slnx`. After changing it, only CI can tell whether it compiles:

```bash
gh run watch <id> -R HoneyBerries/DynamicWallpaper
gh run download <id> -R HoneyBerries/DynamicWallpaper -p 'screenshots-*'
```

CI (`.github/workflows/windows.yml`) tests, publishes all three programs into one folder, then runs
`scripts/smoke-test.ps1` on Windows Server 2025 and Windows 11 (ARM). A change to anything visible or
to desktop behaviour is not verified until you have read `results.txt` and **looked at the
screenshots**. The smoke test depends on the command line switches (`--test`, `--background`,
`--show-menu`, `--page`, `--select`), the log folder and some log message texts.

## Architecture

Separate processes, so a crash or hang in one player or the UI cannot take down the rest:

| Project | Role |
| --- | --- |
| `Core` | Settings model and all rules that can be unit tested without Windows. Tests cover only this. |
| `App` | `DynamicWallpaper.exe`: tray icon, engine, desktop attachment, pausing (WinForms). |
| `WebPlayer` | One WebView2 process per web wallpaper. |
| `Settings` | WinUI 3 window, installed in the `settings\` subfolder. |

mpv (video, GIF, pictures) is another process per monitor. It is GPL and is not shipped; the app looks
for `mpv.exe` only in its own `mpv\` folder.

**Settings flow.** The settings program writes `%APPDATA%\DynamicWallpaper\settings.json` and sets the
named event in `AppPaths.ReloadEvent`; the tray app reloads and `WallpaperEngine.Apply` reconciles.
Both processes touch the file, so reads and writes retry, and a file that could not be read is never
overwritten.

**Engine.** `WallpaperEngine` builds one `PlayerSpec` per monitor and restarts a player only when its
spec changes, so a spec must contain only options that affect that kind of wallpaper. A 500 ms tick
applies `PausePolicy`, replaces lost players and keeps windows placed.

**Player protocol.** mpv is controlled with JSON over a named pipe and found by its window title. The
web player prints `HWND <n>` on stdout and reads `pause`, `resume`, `mute`, `unmute` on stdin. Players
start muted; the engine then unmutes so the same file never sounds twice.

**Desktop layer.** All reliance on undocumented Explorer behaviour is in `App/Desktop/DesktopLayer.cs`.
Windows 11 24H2 changed the window tree ("raised desktop", detected by a window style, not a version
number): players become layered child windows of Progman below the icons. Older layouts use WorkerW.
The classic restore call must never run on the raised layout.

Logs: `%LOCALAPPDATA%\DynamicWallpaper`.
