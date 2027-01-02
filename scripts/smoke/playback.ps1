# Playing, pausing and surviving trouble.

# 2. If mpv has gone missing, for example because a virus scanner took it, the app says so.
Rename-Item "$App\mpv" 'mpv-away'
$missing = LogCount 'mpv, is missing'
Configure $video 'System'
Tell '--background'
Check (WaitLog 'mpv, is missing' $missing) "a missing mpv is reported"
StopAll
Rename-Item "$App\mpv-away" 'mpv'

# 3. A video and a picture show behind the icons, with the mpv that comes with the app.
Configure $video 'System'; StartApp; Desktop; Shot "2-video"
Check (Moves 2) "the video is moving"
Check (Playing $video) "mpv is playing the video"
Usage
StopAll
Configure $picture 'System'; StartApp; Desktop; Shot "3-picture"
Check (Playing $picture) "mpv is showing the picture"
Check (StandsStill) "the picture stands still"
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
Check (Moves 2) "moving again after resuming"

# 5. Keyboard shortcut.
PressPause 'Pausing .*paused by you' "Ctrl+Alt+Shift+P pauses"
Start-Sleep 2; Shot "5-paused"
Check (StandsStill) "a paused video stands still"
PressPause 'Resuming' "Ctrl+Alt+Shift+P resumes"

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
Check (Moves 2) "moving after Explorer restarts"
