# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Dynamic Wallpaper: video and web wallpapers behind the desktop icons on Windows 11, in the style of
Lively Wallpaper.

## Owner's requirements

- C# only, **no JavaScript** (no script injection into pages either). Claude writes all the code.
- Settings UI is WinUI 3. Keep the code organised: one job per folder and file.
- Light and dark themes must both render with readable text and matching colours.
- Commits go straight to `main`. Raising `<Version>` in `Directory.Build.props` publishes a release, so raise it only when asked.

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
screenshots**. The test is split by topic under `scripts/smoke/`; it depends on the command line
switches, log message texts, and the names of controls in the settings window (it clicks them through
UI Automation), so renaming any of those needs the script updated too. There is no Windows machine
here; `pwsh` can at least parse the scripts.

## Architecture

Separate processes, so a crash or hang in one player or the UI cannot take down the rest:

| Project | Role |
| --- | --- |
| `Core` | Settings model and rules, plus the registry hooks both programs share. Tests cover only this. |
| `App` | `DynamicWallpaper.exe`: tray icon, engine, desktop attachment, pausing (WinForms). |
| `WebPlayer` | One WebView2 process per web wallpaper, and per video or picture when mpv is absent. |
| `Settings` | WinUI 3 window, installed in the `settings\` subfolder. |

mpv (video, GIF, pictures) is another process per monitor. It is GPL, optional and not shipped; the app
looks for `mpv.exe` only in its own folder and its `mpv\` subfolder. Both paths must keep working: without
mpv, `MediaPage` generates a script-free page, which cannot change speed or volume level.

**Settings flow.** The settings program writes `%APPDATA%\DynamicWallpaper\settings.json` and sets the
named event in `AppPaths.ReloadEvent`; the tray app reloads and `WallpaperEngine.Apply` reconciles.
Both processes touch the file, so they take turns through a named mutex, the settings window re-reads it
when the tray app changes it, and a file that could not be read is never overwritten.

**Commands.** A second copy of the tray app forwards its command line (`AppCommand`) to the running one
over a named pipe (`CommandPipe`). The Explorer right-click entry is just `--set "%1"`.

**Engine.** `WallpaperEngine` builds one `PlayerSpec` per monitor (or one for all, when spanning) and restarts a player only when its
spec changes, so a spec must contain only options that affect that kind of wallpaper. A 500 ms tick
applies `PausePolicy`, replaces lost players, keeps windows placed and notices when night starts or ends.
What a monitor shows is decided in one place, `AppSettings.SourceFor`. When a wallpaper changes, the old
player stays until the new one is attached (`Slot.Previous`).

**Player protocol.** mpv is controlled with JSON over a named pipe and found by its window title. The
web player prints `HWND <n>` on stdout and reads `pause`, `resume`, `mute`, `unmute` on stdin. Players
start muted; the engine then unmutes so the same file never sounds twice.

**Pausing a web player** differs by content: a silent video is only hidden (the browser pauses it), a
video with sound is suspended and reloaded on resume (suspended media does not wake), and web pages are
suspended. Each live web player needs its own browser profile (`WebProfiles`).

**Desktop layer.** All reliance on undocumented Explorer behaviour is in `App/Desktop/DesktopLayer.cs`.
Windows 11 24H2 changed the window tree ("raised desktop", detected by a window style, not a version
number): players become layered child windows of Progman below the icons. Older layouts use WorkerW.
The classic restore call must never run on the raised layout.

Logs: `%LOCALAPPDATA%\DynamicWallpaper`.
