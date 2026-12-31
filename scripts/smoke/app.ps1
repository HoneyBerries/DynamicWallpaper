# Live changes, single instance, commands, clean-up and the playlist.

# 8. A change saved by the settings program applies at once, without taking the keyboard focus
# from the window being typed in.
Start-Sleep 3
$typing = New-Object System.Windows.Forms.Form -Property @{ Text = 'Typing'; Width = 300; Height = 200 }
$typing.Show(); $typing.Activate(); Pump 1000
foreach ($next in @{ File = $second; Kind = 'video' }, @{ File = $web; Kind = 'web page' }) {
    $attached = LogCount 'Desktop: attached'
    $focus = [Smoke.User32]::GetForegroundWindow()
    Configure $next.File 'System'
    $reload = [System.Threading.EventWaitHandle]::OpenExisting('DynamicWallpaper.Reload'); $reload.Set() | Out-Null; $reload.Dispose()
    Check (WaitLog 'Desktop: attached' $attached 40) "a saved change applies live ($($next.Kind))"
    Pump 3000; Shot "8-after-change-$($next.Kind -replace ' ', '-')"
    $after = [Smoke.User32]::GetForegroundWindow()
    Note "  focus before: $(Describe $focus), after: $(Describe $after)"
    Check ($after -eq $focus) "starting a $($next.Kind) leaves the keyboard focus alone"
}
$typing.Close(); $typing.Dispose()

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

# 11. The command line controls the running copy.
Configure $video 'System'; StartApp
function Tell($arguments) { Start-Process "$App\DynamicWallpaper.exe" -ArgumentList $arguments }
$paused = LogCount 'Pausing .*paused by you'; $resumed = LogCount 'Resuming'
Tell '--pause'; Check (WaitLog 'Pausing .*paused by you' $paused) "--pause pauses"
Tell '--resume'; Check (WaitLog 'Resuming' $resumed) "--resume resumes"
$attached = LogCount 'Desktop: attached'
Tell "--set `"$second`""
Check (WaitLog 'Desktop: attached' $attached) "--set changes the wallpaper"
Check ((ReadSettings).Monitors.'*' -eq $second) "--set is saved"
Tell '--quit'
Start-Sleep 5
Check (-not (Get-Process DynamicWallpaper, mpv -ErrorAction SilentlyContinue)) "--quit closes the app and its player"
StopAll

# 12. At night another wallpaper shows. The app watches the clock: nothing tells it the night has ended.
function At($seconds) { (Get-Date).AddSeconds($seconds).ToString('HH:mm:ss') }
Configure $web 'System' @{ Night = @{ Enabled = $true; Source = $second; From = At -3600; Until = At 45 } }
StartApp
Check ([bool](Get-Process mpv -ErrorAction SilentlyContinue)) "the night wallpaper shows at night"
$attached = LogCount 'Desktop: attached'
Check (WaitLog 'Desktop: attached' $attached 90) "the day wallpaper returns when the night ends"
Start-Sleep 3
Check (-not (Get-Process mpv -ErrorAction SilentlyContinue)) "the night wallpaper is closed in the day"
StopAll
# With nothing to show by day, the clock is still watched.
$attached = LogCount 'Desktop: attached'
Configure $web 'System' @{ Night = @{ Enabled = $true; Source = $second; From = At 30; Until = At 3600 }; Monitors = @{} }
Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background"
Check (WaitLog 'Desktop: attached' $attached 90) "the night wallpaper starts by itself"
StopAll

# 13. The playlist moves on.
Configure $video 'Dark' @{ Playlist = @{ Enabled = $true; IntervalMinutes = 1; Items = @($video, $second) }; Monitors = @{} }
StartApp; Desktop; Shot "5-playlist-first"
$attached = LogCount 'Desktop: attached'
Check (WaitLog 'Desktop: attached' $attached 90) "the playlist changes the wallpaper"
Start-Sleep 4; Shot "5-playlist-next"
StopAll
