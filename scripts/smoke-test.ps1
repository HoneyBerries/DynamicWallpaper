# Runs the built app on a build machine, checks how it behaves, then saves screenshots and logs.
# Each check writes "ok: ..." or "FAILED: ..." to results.txt.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Continue'
$App = (Resolve-Path $App).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace Smoke -Name User32 -MemberDefinition '[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();'

$config = "$env:APPDATA\DynamicWallpaper"
$log = "$env:LOCALAPPDATA\DynamicWallpaper\dynamicwallpaper.log"

function Note($text) { Write-Host $text; Add-Content "$Out\results.txt" $text }
function Check($ok, $what) { if ($ok) { Note "ok: $what" } else { Note "FAILED: $what" } }

function Capture {
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bitmap = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $g.Dispose()
    $bitmap
}
function Shot($name) { $bitmap = Capture; $bitmap.Save("$Out\$name.png"); $bitmap.Dispose() }

# Colours on a grid over the desktop, leaving out the icons on the left and the taskbar.
function Sample {
    $bitmap = Capture
    $colours = for ($x = 150; $x -lt $bitmap.Width; $x += 17) {
        for ($y = 5; $y -lt $bitmap.Height - 60; $y += 17) { $bitmap.GetPixel($x, $y).ToArgb() }
    }
    $bitmap.Dispose()
    , $colours
}
function Changes($seconds) {
    $first = Sample; Start-Sleep -Seconds $seconds; $second = Sample
    @(0..($first.Count - 1) | Where-Object { $first[$_] -ne $second[$_] }).Count
}

# Escape closes the Start menu if Windows opened it.
function Desktop { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 3 }
function StopAll { Get-Process DynamicWallpaper*, mpv -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2 }

function LogCount($pattern) { if (Test-Path $log) { @(Select-String -Path $log -Pattern $pattern).Count } else { 0 } }
# Waits for a new log line matching the pattern, one more than there were before.
function WaitLog($pattern, $before, $seconds = 20) {
    for ($i = 0; $i -lt $seconds * 4; $i++) {
        if ((LogCount $pattern) -gt $before) { return $true }
        Pump 250
    }
    return $false
}
# Waits while keeping any window made by this script responsive.
function Pump($milliseconds) {
    $end = (Get-Date).AddMilliseconds($milliseconds)
    do { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 50 } while ((Get-Date) -lt $end)
}
# CPU seconds used by all processes of a name during the next few seconds.
function CpuUse($name, $seconds) {
    $a = (Get-Process $name -ErrorAction SilentlyContinue | Measure-Object CPU -Sum).Sum
    Start-Sleep $seconds
    $b = (Get-Process $name -ErrorAction SilentlyContinue | Measure-Object CPU -Sum).Sum
    [math]::Round($b - $a, 2)
}
function Usage {
    foreach ($name in 'DynamicWallpaper', 'DynamicWallpaper.WebPlayer', 'mpv', 'msedgewebview2') {
        $all = Get-Process $name -ErrorAction SilentlyContinue
        if (-not $all) { continue }
        $memory = [math]::Round(($all | Measure-Object WorkingSet64 -Sum).Sum / 1MB)
        $cpu = CpuUse $name 4
        Note "  usage: $name x$(@($all).Count): $memory MB, $cpu CPU seconds in 4 s"
    }
}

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
$bitmap = Capture; $middle = $bitmap.GetPixel($bitmap.Width - 100, 100); $bitmap.Dispose()
Check ($middle.R -eq 147 -and $middle.G -eq 112 -and $middle.B -eq 219) "colour test shows behind the icons"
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

function Configure($source, $theme, $extra) {
    $settings = @{
        Monitors = @{ '*' = $source }
        Library = @(@{ Source = $video; Name = 'Colour bars' }, @{ Source = $second; Name = 'Fractal' }, @{ Source = $web; Name = 'Drift' })
        Pause = @{ WhenCovered = $false; OnBattery = $false; OnRemoteDesktop = $false; OnFullScreen = $false }
        Theme = $theme
    }
    if ($extra) { foreach ($key in $extra.Keys) { $settings[$key] = $extra[$key] } }
    $settings | ConvertTo-Json -Depth 5 | Set-Content "$config\settings.json"
}
function StartApp {
    $before = LogCount 'Desktop: attached'
    Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background"
    Check (WaitLog 'Desktop: attached' $before 60) "a player attached to the desktop"
    Start-Sleep 4
}

# 2a. Without mpv, the web player plays the video itself. Silent and audible videos pause differently.
foreach ($case in @{ File = $video; Volume = 0; Name = 'silent' }, @{ File = "$media\tone.mp4"; Volume = 40; Name = 'audible' }) {
    $name = $case.Name
    Configure $case.File 'System' @{ Library = @(@{ Source = $case.File; Name = 'Clip'; Volume = $case.Volume }) }
    StartApp; Desktop; Shot "2a-$name-without-mpv"
    Check ((Changes 2) -gt 5) "without mpv, the $name video is moving"
    $paused = LogCount 'Pausing .*paused by you'; $resumed = LogCount 'Resuming'
    [System.Windows.Forms.SendKeys]::SendWait('^%+p')
    Check (WaitLog 'Pausing .*paused by you' $paused 8) "without mpv, the $name video pauses"
    Start-Sleep 3; Shot "2a-$name-paused"
    Check (@(Sample | Sort-Object -Unique).Count -gt 5) "without mpv, the paused $name video keeps its picture"
    Check ((Changes 2) -eq 0) "without mpv, the paused $name video stands still"
    $used = CpuUse msedgewebview2 3
    Check ($used -lt 1) "without mpv, the paused $name video uses little CPU ($used s in 3 s)"
    [System.Windows.Forms.SendKeys]::SendWait('^%+p')
    Check (WaitLog 'Resuming' $resumed 8) "without mpv, the $name video resumes"
    Start-Sleep 4; Shot "2a-$name-resumed"
    Check ((Changes 2) -gt 5) "without mpv, the $name video moves again"
    Usage
    StopAll
}
$failed = LogCount 'Web player failed'
Configure "$media\oldcodec.mp4" 'System'
Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background"
Check (WaitLog 'Web player failed' $failed 40) "without mpv, a format it cannot play is reported"
StopAll

# The rest is done with mpv installed.
$mpv = Get-ChildItem "$env:ChocolateyInstall\lib\mpv*" -Recurse -Filter mpv.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($mpv) { Copy-Item "$($mpv.DirectoryName)\*" "$App\mpv" -Recurse -Force } else { Note "FAILED: mpv could not be installed" }

# 2 and 3. A video and a web page play behind the icons.
Configure $video 'System'; StartApp; Desktop; Shot "2-video"
Check ((Changes 2) -gt 5) "the video is moving"
Check ([bool](Get-Process mpv -ErrorAction SilentlyContinue)) "mpv is running"
Usage
StopAll
Configure $web 'System'; StartApp; Desktop; Shot "3-web"
Check ((Changes 4) -gt 5) "the web page is animating"
Usage
StopAll

# 4. A maximised window pauses the wallpaper, and it resumes afterwards.
Configure $video 'System' @{ Pause = @{ WhenCovered = $true; OnBattery = $false; OnRemoteDesktop = $false; OnFullScreen = $false } }
StartApp; Desktop
$paused = LogCount 'Pausing .*covered'; $resumed = LogCount 'Resuming'
$cover = New-Object System.Windows.Forms.Form -Property @{ Text = 'Cover'; WindowState = 'Maximized' }
$cover.Show(); $cover.Activate()
Check (WaitLog 'Pausing .*covered' $paused) "pauses when covered"
Pump 2000
$used = CpuUse mpv 3
Check ($used -lt 0.6) "a paused video uses almost no CPU ($used s in 3 s)"
$cover.Close(); $cover.Dispose()
Check (WaitLog 'Resuming' $resumed) "resumes when uncovered"
Start-Sleep 2
Check ((Changes 2) -gt 5) "moving again after resuming"

# 5. Keyboard shortcut.
$paused = LogCount 'Pausing .*paused by you'; $resumed = LogCount 'Resuming'
[System.Windows.Forms.SendKeys]::SendWait('^%+p')
Check (WaitLog 'Pausing .*paused by you' $paused 8) "Ctrl+Alt+Shift+P pauses"
[System.Windows.Forms.SendKeys]::SendWait('^%+p')
Check (WaitLog 'Resuming' $resumed 8) "Ctrl+Alt+Shift+P resumes"

# 6. A player that dies is replaced.
$attached = LogCount 'Desktop: attached'
Get-Process mpv -ErrorAction SilentlyContinue | Stop-Process -Force
Check (WaitLog 'Desktop: attached' $attached) "a killed player is restarted"

# 7. Explorer restarting takes the desktop windows with it.
$attached = LogCount 'Desktop: attached'
Get-Process explorer | Stop-Process -Force
Start-Sleep 6
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer }
Check (WaitLog 'Desktop: attached' $attached 60) "attaches again after Explorer restarts"
Start-Sleep 8; Desktop; Shot "7-after-explorer-restart"
Check ((Changes 2) -gt 5) "moving after Explorer restarts"

# 8. A change saved by the settings program applies at once, without taking the keyboard focus.
Start-Sleep 3
$attached = LogCount 'Desktop: attached'
$focus = [Smoke.User32]::GetForegroundWindow()
Configure $second 'System'
$reload = [System.Threading.EventWaitHandle]::OpenExisting('DynamicWallpaper.Reload'); $reload.Set() | Out-Null; $reload.Dispose()
Check (WaitLog 'Desktop: attached' $attached) "a saved change applies live"
Start-Sleep 3; Shot "8-after-change"
Check ([Smoke.User32]::GetForegroundWindow() -eq $focus) "starting a wallpaper leaves the keyboard focus alone"

# 9. Running the program again opens the settings of the running copy.
Start-Process "$App\DynamicWallpaper.exe"
Start-Sleep 8
Check ([bool](Get-Process DynamicWallpaper.Settings -ErrorAction SilentlyContinue)) "running it again opens settings"
Check (@(Get-Process DynamicWallpaper -ErrorAction SilentlyContinue).Count -eq 1) "only one copy runs"
Get-Process DynamicWallpaper.Settings -ErrorAction SilentlyContinue | Stop-Process -Force

# 10. Players must not outlive the app, even if it is killed.
Get-Process DynamicWallpaper | Stop-Process -Force
Start-Sleep 3
Check (-not (Get-Process mpv, DynamicWallpaper.WebPlayer -ErrorAction SilentlyContinue)) "players close with the app"
StopAll

# 11. Every settings page in both themes, and the tray menu.
foreach ($theme in 'Light', 'Dark') {
    Configure $video $theme @{ Pause = @{ Apps = @(@{ Process = 'game' }) }; Playlist = @{ Items = @($video) } }
    foreach ($page in 'library', 'playlist', 'performance', 'general') {
        $p = Start-Process "$App\settings\DynamicWallpaper.Settings.exe" -ArgumentList "--page $page --select" -PassThru
        Start-Sleep 12; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep 1; Shot "4-$($theme.ToLower())-$page"
        Check (-not $p.HasExited) "settings page $page ($theme) stays open"
        $p | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2
    }
    Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background --show-menu"
    Start-Sleep 6; Shot "6-$($theme.ToLower())-tray-menu"
    StopAll
}

# 12. The playlist moves on.
Configure $video 'Dark' @{ Playlist = @{ Enabled = $true; IntervalMinutes = 1; Items = @($video, $second) }; Monitors = @{} }
StartApp; Desktop; Shot "5-playlist-first"
$attached = LogCount 'Desktop: attached'
Check (WaitLog 'Desktop: attached' $attached 90) "the playlist changes the wallpaper"
Start-Sleep 4; Shot "5-playlist-next"
StopAll

Copy-Item "$env:LOCALAPPDATA\DynamicWallpaper\*.log" $Out
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-20) } -ErrorAction SilentlyContinue |
    Where-Object { $_.Message -match 'DynamicWallpaper|mpv' } | Format-List TimeCreated, Message | Out-File "$Out\crashes.txt"
if (Select-String -Path "$Out\results.txt" -Pattern 'FAILED' -Quiet) { exit 1 }
