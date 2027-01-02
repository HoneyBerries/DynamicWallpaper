# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Dynamic Wallpaper: video and picture wallpapers behind the desktop icons on Windows 11, in the style of
Lively Wallpaper.

## Owner's requirements

- C# only, **no JavaScript**. Claude writes all the code.
- No web wallpapers: the owner had web playback removed.
- Settings UI is WinUI 3. Keep the code organised: one job per folder and file.
- Light and dark themes must both render with readable text and matching colours.
- Commits go straight to `main`. Raising `<Version>` in `Directory.Build.props` publishes a release, so raise it only when asked.

## Commands

```bash
dotnet build -c Release                      # Core, tray app, tests (works on Linux too)
dotnet test -c Release
dotnet test -c Release --filter "FullyQualifiedName~PlaylistTests"   # one class or test
```

`DynamicWallpaper.Settings` (WinUI 3) builds only on Windows, so it is deliberately left out of
`DynamicWallpaper.slnx`. After changing it, only CI can tell whether it compiles:

```bash
gh run watch <id> -R HoneyBerries/DynamicWallpaper
gh run download <id> -R HoneyBerries/DynamicWallpaper -p 'screenshots-*'
```

CI (`.github/workflows/windows.yml`) tests, publishes both programs, combines them
and mpv into one folder (`scripts/package.ps1`), then runs `scripts/smoke-test.ps1` on Windows Server 2025 and Windows 11
(ARM). A change to anything visible or to desktop behaviour is not verified until you have read `results.txt` and **looked at the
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
| `Settings` | `DynamicWallpaper.Settings.exe`: the WinUI 3 window. |

The two programs share one folder, so .NET ships once. `package.ps1` stops if they bring clashing files.

mpv shows every wallpaper (video, GIF, picture), in another process per monitor. It is not in this repository:
`scripts/package.ps1` downloads one fixed version, checks its hash and puts it in the `mpv\` subfolder, the only
place the app looks. There is no other player, so if `mpv.exe` is missing the app can only say so.

**Settings flow.** The settings program writes `%APPDATA%\DynamicWallpaper\settings.json` and sets the
named event in `AppPaths.ReloadEvent`; the tray app reloads and `WallpaperEngine.Apply` reconciles.
Both processes touch the file, so they take turns through a named mutex, the settings window re-reads it
when the tray app changes it, and a file that could not be read is never overwritten.

**Commands.** A second copy of the tray app forwards its command line (`AppCommand`) to the running one
over a named pipe (`CommandPipe`). The Explorer right-click entry is just `--set "%1"`.

**Engine.** `WallpaperEngine` builds one `PlayerSpec` per monitor (or one for all, when spanning) and restarts a player only when its
spec changes. A 500 ms tick applies `PausePolicy`, replaces lost players, keeps windows placed and notices when night starts or ends.
What a monitor shows is decided in one place, `AppSettings.SourceFor`. When a wallpaper changes, the old
player stays until the new one is attached (`Slot.Previous`).

**Player protocol.** mpv is controlled with JSON over a named pipe and found by its window title. Players
start muted; the engine then unmutes so the same file never sounds twice.

**Desktop layer.** All reliance on undocumented Explorer behaviour is in `App/Desktop/DesktopLayer.cs`.
Windows 11 24H2 changed the window tree ("raised desktop", detected by a window style, not a version
number): players become layered child windows of Progman below the icons. Older layouts use WorkerW.
The classic restore call must never run on the raised layout.

Logs: `%LOCALAPPDATA%\DynamicWallpaper`.
