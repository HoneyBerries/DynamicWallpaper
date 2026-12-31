# Runs the built app on a build machine, checks how it behaves, then saves screenshots and logs.
# Each check writes "ok: ..." or "FAILED: ..." to results.txt.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Continue'
$App = (Resolve-Path $App).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Smoke -Name User32 -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr window, out uint process);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(System.IntPtr window, System.Text.StringBuilder name, int max);
'@

$config = "$env:APPDATA\DynamicWallpaper"
$log = "$env:LOCALAPPDATA\DynamicWallpaper\dynamicwallpaper.log"
. "$PSScriptRoot\smoke\helpers.ps1"
. "$PSScriptRoot\smoke\ui-automation.ps1"

Note "Windows $([Environment]::OSVersion.Version), $([Environment]::ProcessorCount) processors"
# The ARM image can be left on the first-run privacy screen, or pop up windows of its own, which cover the desktop.
New-Item -Force "HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE" | Set-ItemProperty -Name DisablePrivacyExperience -Value 1
Get-Process WWAHost, UserOOBEBroker, CloudExperienceHostBroker, wsl -ErrorAction SilentlyContinue | Stop-Process -Force
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Note "Explorer was not running; starting it"; Start-Process explorer; Start-Sleep 10 }
Set-Content "$([Environment]::GetFolderPath('Desktop'))\An icon.txt" "test"
Desktop; Shot "0-before"

# 1. A plain colour behind the icons.
Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--test"
Start-Sleep 8; Shot "1-colour-test"
# Most of the desktop, as the build machine may have windows of its own open over part of it.
$points = Sample
$purple = [System.Drawing.Color]::FromArgb(147, 112, 219).ToArgb()
Check (@($points | Where-Object { $_ -eq $purple }).Count -gt $points.Count / 2) "colour test shows behind the icons"
StopAll

choco install mpv ffmpeg -y --no-progress | Out-Null
$media = Join-Path (Split-Path $Out) "media"
New-Item -ItemType Directory -Force $media | Out-Null
ffmpeg -y -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 5 -pix_fmt yuv420p "$media\bars.mp4"
ffmpeg -y -loglevel error -f lavfi -i mandelbrot=size=1280x720:rate=30 -t 5 -pix_fmt yuv420p "$media\fractal.mp4"
$video = "$media\bars.mp4"; $second = "$media\fractal.mp4"; $web = "$App\samples\Drift\Drift.html"
# A clip with a sound track, and one in a format only mpv can play.
ffmpeg -y -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -f lavfi -i sine=frequency=440 -t 30 -pix_fmt yuv420p -shortest "$media\tone.mp4"
ffmpeg -y -loglevel error -f lavfi -i testsrc2=size=640x360:rate=30 -t 3 -c:v mpeg4 "$media\oldcodec.mp4"
New-Item -ItemType Directory -Force $config | Out-Null

. "$PSScriptRoot\smoke\playback.ps1"
. "$PSScriptRoot\smoke\app.ps1"
. "$PSScriptRoot\smoke\settings.ps1"

Copy-Item "$env:LOCALAPPDATA\DynamicWallpaper\*.log" $Out
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-20) } -ErrorAction SilentlyContinue |
    Where-Object { $_.Message -match 'DynamicWallpaper|mpv' } | Format-List TimeCreated, Message | Out-File "$Out\crashes.txt"
if (Select-String -Path "$Out\results.txt" -Pattern 'FAILED' -Quiet) { exit 1 }
