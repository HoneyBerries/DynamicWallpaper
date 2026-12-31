# Runs the built app on a build machine, then saves screenshots and logs.
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Continue'
$App = (Resolve-Path $App).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

function Shot($name) {
    $b = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bitmap = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bitmap.Save("$Out\$name.png")
    $g.Dispose(); $bitmap.Dispose()
}
# Escape closes the Start menu if Windows opened it.
function Desktop { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 3 }
function StopAll { Get-Process DynamicWallpaper*, mpv, notepad -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2 }
function Note($text) { Write-Host $text; Add-Content "$Out\results.txt" $text }

Note "Windows $([Environment]::OSVersion.Version)"
# The ARM image can be left on the first-run privacy screen, which covers the desktop.
New-Item -Force "HKLM:\SOFTWARE\Policies\Microsoft\Windows\OOBE" | Set-ItemProperty -Name DisablePrivacyExperience -Value 1
Get-Process WWAHost, UserOOBEBroker, CloudExperienceHostBroker -ErrorAction SilentlyContinue | Stop-Process -Force
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Note "Explorer was not running; starting it"; Start-Process explorer; Start-Sleep 10 }
Set-Content "$([Environment]::GetFolderPath('Desktop'))\An icon.txt" "test"
Desktop; Shot "0-before"

Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--test"
Start-Sleep 8; Shot "1-colour-test"; StopAll

choco install mpv ffmpeg -y --no-progress | Out-Null
$mpv = Get-ChildItem "$env:ChocolateyInstall\lib\mpv*" -Recurse -Filter mpv.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($mpv) { Copy-Item "$($mpv.DirectoryName)\*" "$App\mpv" -Recurse -Force } else { Note "FAILED: mpv could not be installed" }
$media = Join-Path (Split-Path $Out) "media"
New-Item -ItemType Directory -Force $media | Out-Null
ffmpeg -y -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 5 -pix_fmt yuv420p "$media\bars.mp4"
ffmpeg -y -loglevel error -f lavfi -i mandelbrot=size=1280x720:rate=30 -t 5 -pix_fmt yuv420p "$media\fractal.mp4"
$video = "$media\bars.mp4"; $second = "$media\fractal.mp4"; $web = "$App\samples\drift.html"
$config = "$env:APPDATA\DynamicWallpaper"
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
function Running { Get-Process DynamicWallpaper*, mpv -ErrorAction SilentlyContinue | ForEach-Object { Note "  running: $($_.ProcessName)" } }
function StartApp { Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background"; Start-Sleep 20 }

Configure $video 'System'; StartApp; Desktop; Shot "2-video"; Note "video:"; Running; StopAll
Configure $web 'System'; StartApp; Desktop; Shot "3-web"; Note "web:"; Running; StopAll

# A maximised window must pause the wallpaper.
Configure $video 'System' @{ Pause = @{ WhenCovered = $true; OnBattery = $false; OnRemoteDesktop = $false } }
StartApp; Start-Process notepad -WindowStyle Maximized; Start-Sleep 6; StopAll
if (Select-String -Path "$env:LOCALAPPDATA\DynamicWallpaper\dynamicwallpaper.log" -Pattern 'Pausing .*covered' -Quiet) { Note "pause when covered: ok" } else { Note "FAILED: did not pause when covered" }

# Every settings page in both themes, and a live change from the settings program's side.
foreach ($theme in 'Light', 'Dark') {
    Configure $video $theme @{ Pause = @{ Apps = @(@{ Process = 'game' }) }; Playlist = @{ Items = @($video) } }
    foreach ($page in 'library', 'playlist', 'performance', 'general') {
        $p = Start-Process "$App\settings\DynamicWallpaper.Settings.exe" -ArgumentList "--page $page --select" -PassThru
        Start-Sleep 12; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep 1; Shot "4-$($theme.ToLower())-$page"
        if ($p.HasExited) { Note "FAILED: settings page $page ($theme) closed by itself" }
        $p | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep 2
    }
    Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background --show-menu"
    Start-Sleep 6; Shot "6-$($theme.ToLower())-tray-menu"
    StopAll
}

Configure $video 'Dark' @{ Playlist = @{ Enabled = $true; IntervalMinutes = 1; Items = @($video, $second) }; Monitors = @{} }
StartApp; Desktop; Shot "5-playlist-first"; Start-Sleep 60; Shot "5-playlist-next"; Note "playlist:"; Running; StopAll

Copy-Item "$env:LOCALAPPDATA\DynamicWallpaper\*.log" $Out
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-20) } -ErrorAction SilentlyContinue |
    Where-Object { $_.Message -match 'DynamicWallpaper|mpv' } | Format-List TimeCreated, Message | Out-File "$Out\crashes.txt"
if (Select-String -Path "$Out\results.txt" -Pattern 'FAILED' -Quiet) { exit 1 }
