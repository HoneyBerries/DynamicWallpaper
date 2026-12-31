# Playing, pausing and surviving trouble, without and with mpv.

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
    Check (@((Sample) | Sort-Object -Unique).Count -gt 5) "without mpv, the paused $name video keeps its picture"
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
