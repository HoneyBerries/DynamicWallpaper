# The settings window: how every page looks, then using it the way a person would.

# 14. Every settings page in both themes, and the tray menu.
foreach ($theme in 'Light', 'Dark') {
    Configure $video $theme @{ Pause = @{ Apps = @(@{ Process = 'game' }) }; Playlist = @{ Items = @($video) } }
    foreach ($page in 'library', 'playlist', 'performance', 'general') {
        $p = Start-Process "$App\settings\DynamicWallpaper.Settings.exe" -ArgumentList "--page $page --select" -PassThru
        Start-Sleep 12; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep 1; Shot "4-$($theme.ToLower())-$page"
        Check (-not $p.HasExited) "settings page $page ($theme) stays open"
        $p | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2
    }
    Tell '--background --show-menu'
    Start-Sleep 6; Shot "6-$($theme.ToLower())-tray-menu"
    $change = Element (ProcessWindow DynamicWallpaper) 'Change wallpaper' 'MenuItem'
    Expand $change
    Shot "6-$($theme.ToLower())-tray-list"
    $attached = LogCount 'Desktop: attached'
    Press (Element $change 'Fractal' 'MenuItem')
    Check (WaitLog 'Desktop: attached' $attached) "a wallpaper can be chosen from the tray menu ($theme)"
    Check ((ReadSettings).Monitors.'*' -eq $second) "the choice from the tray menu is saved ($theme)"
    StopAll
}

# 15. From nothing, like a first install.
Remove-Item "$config\settings.json*" -Force -ErrorAction SilentlyContinue
Start-Process "$App\DynamicWallpaper.exe"
$window = SettingsWindow
Check ($null -ne $window) "the first start opens the settings window"
Start-Sleep 6; Shot "9-first-run"
Check ($null -ne (Element $window 'Add a video or picture, or drop files here.' 'Text')) "an empty library says what to do"

# Wallpapers added from outside, as the file picker cannot be used from here.
$attached = LogCount 'Desktop: attached'
Tell "--set `"$second`""
Check (WaitLog 'Desktop: attached' $attached 40) "the first wallpaper can be set"
$attached = LogCount 'Desktop: attached'
Tell "--set `"$video`""
Check (WaitLog 'Desktop: attached' $attached 40) "a second wallpaper can be set"
Start-Sleep 3; Shot "9-library"

$attached = LogCount 'Desktop: attached'
Choose (Element $window 'fractal' 'ListItem')
Press (Element $window 'Set as wallpaper' 'Button')
Check (WaitLog 'Desktop: attached' $attached 40) "'Set as wallpaper' shows the chosen wallpaper"
Desktop; Shot "9-chosen-wallpaper"
Check (Playing $second) "the chosen wallpaper is playing"

$window = OpenSettings
Choose (Element $window 'fractal' 'ListItem')
Press (Element $window 'Stop showing on this monitor' 'Button')
Start-Sleep 5
Check (-not (Get-Process mpv -ErrorAction SilentlyContinue)) "'Stop showing' removes the wallpaper"

Choose (Element $window 'Playlist' 'ListItem')
Flip (Element $window 'bars' 'CheckBox')
Flip (Element $window 'fractal' 'CheckBox')
Flip (Element $window 'Play a playlist')
Start-Sleep 2
Check (@((ReadSettings).Playlist.Items).Count -eq 2 -and (ReadSettings).Playlist.Enabled) "a playlist can be made"
Flip (Element $window 'Play a playlist')

Flip (Element $window 'Show another wallpaper at night')
$list = Element $window 'Night wallpaper' 'ComboBox'
Reveal $list
Expand $list
Choose (Element $window 'bars' 'ListItem')
$night = (ReadSettings).Night
Check ($night.Enabled -and $night.Source -eq $video) "a night wallpaper can be chosen"
Shot "9-night"
Flip (Element $window 'Show another wallpaper at night')

Choose (Element $window 'Performance' 'ListItem')
TypeInto (Element (Element $window 'Program name') $null 'Edit') 'mspaint.exe'
Press (Element $window 'Add' 'Button')
Start-Sleep 2; Shot "9-app-rule"
Check (@((ReadSettings).Pause.Apps.Process) -contains 'mspaint') "an app rule can be added"

Choose (Element $window 'General' 'ListItem')
foreach ($theme in 'Dark', 'Light') {
    Expand (Element $window 'Theme' 'ComboBox')
    Choose (Element $window $theme 'ListItem')
    Start-Sleep 2; Shot "9-switched-to-$($theme.ToLower())"
    Check ((ReadSettings).Theme -eq $theme) "switching to the $theme theme works"
    # The end of the playlist page, which the screenshots of each page do not reach.
    Choose (Element $window 'Playlist' 'ListItem')
    ScrollToEnd $window
    Shot "9-night-times-$($theme.ToLower())"
    Choose (Element $window 'General' 'ListItem')
}

Flip (Element $window 'Start with Windows')
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Check ((Get-ItemProperty $run).DynamicWallpaper -eq "`"$App\DynamicWallpaper.exe`" --background") "'Start with Windows' registers this copy"
Flip (Element $window 'Start with Windows')
Check ($null -eq (Get-ItemProperty $run).DynamicWallpaper) "'Start with Windows' can be turned off"

$entry = 'HKCU:\Software\Classes\SystemFileAssociations\.mp4\shell\DynamicWallpaper'
$menu = 'Add "Set as Dynamic Wallpaper" to the right-click menu of videos and pictures'
Flip (Element $window $menu)
$line = if (Test-Path "$entry\command") { (Get-Item "$entry\command").GetValue('') }
Check ($line -eq "`"$App\DynamicWallpaper.exe`" --set `"%1`"") "the right-click entry runs this copy"
# Run what Explorer would run, with a name that needs its quotes.
Copy-Item $video "$media\my video.mp4"
$attached = LogCount 'Desktop: attached'
if ($line -match '^"([^"]+)" (.*)$') { Start-Process $Matches[1] -ArgumentList $Matches[2].Replace('%1', "$media\my video.mp4") }
Check (WaitLog 'Desktop: attached' $attached) "the right-click entry sets the wallpaper"
$window = OpenSettings
Flip (Element $window $menu)
Check (-not (Test-Path $entry)) "the right-click entry can be removed"
Flip (Element $window 'Mute all wallpapers')
$saved = ReadSettings
Check ($saved.MuteAll -and $saved.Monitors.'*' -eq "$media\my video.mp4") "the settings window keeps a change made outside it"
# A file that does not exist must not take the place of the wallpaper in use.
Tell "--set `"$media\missing.mp4`""
Start-Sleep 3
Check ((ReadSettings).Monitors.'*' -eq "$media\my video.mp4") "setting a missing file changes nothing"
StopAll
