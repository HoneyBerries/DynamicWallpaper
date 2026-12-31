# Starts each part of the app on a build machine, then saves screenshots and the log.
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
function Desktop { (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 3 }
function StopAll { Get-Process DynamicWallpaper*, mpv -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2 }
function Note($text) { Write-Host $text; Add-Content "$Out\results.txt" $text }

Note "Windows $([Environment]::OSVersion.Version)"
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Note "Explorer was not running; starting it"; Start-Process explorer; Start-Sleep 10 }
Set-Content "$([Environment]::GetFolderPath('Desktop'))\An icon.txt" "test"
Desktop; Shot "0-before"

# 1. The plain colour test
Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--test"
Start-Sleep 8; Shot "1-colour-test"; StopAll

# 2 and 3. A video and a web wallpaper
choco install mpv ffmpeg -y --no-progress | Out-Null
$mpv = Get-ChildItem "$env:ChocolateyInstall\lib\mpv*" -Recurse -Filter mpv.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($mpv) { Copy-Item "$($mpv.DirectoryName)\*" "$App\mpv" -Recurse -Force } else { Note "mpv could not be installed" }
ffmpeg -y -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=30 -t 5 -pix_fmt yuv420p "$Out\..\test.mp4"
$config = "$env:APPDATA\DynamicWallpaper"
New-Item -ItemType Directory -Force $config | Out-Null

function Play($source, $name) {
    @{ Monitors = @{ '*' = @{ Source = $source; Volume = 0 } }; PauseWhenCovered = $false; PauseOnBattery = $false } |
        ConvertTo-Json -Depth 4 | Set-Content "$config\settings.json"
    Start-Process "$App\DynamicWallpaper.exe" -ArgumentList "--background"
    Start-Sleep 25; Desktop; Shot "$name-a"; Start-Sleep 2; Shot "$name-b"
    Get-Process DynamicWallpaper*, mpv -ErrorAction SilentlyContinue | ForEach-Object { Note "running: $($_.ProcessName)" }
    StopAll
}
Play (Resolve-Path "$Out\..\test.mp4").Path "2-video"
Play "$App\samples\drift.html" "3-web"

# 4. The WinUI 3 settings window
Start-Process "$App\settings\DynamicWallpaper.Settings.exe"
Start-Sleep 20; Shot "4-settings"
if (-not (Get-Process DynamicWallpaper.Settings -ErrorAction SilentlyContinue)) { Note "FAILED: settings program is not running" }
StopAll

Copy-Item "$env:LOCALAPPDATA\DynamicWallpaper\dynamicwallpaper.log" $Out -ErrorAction SilentlyContinue
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-15) } -ErrorAction SilentlyContinue |
    Where-Object { $_.Message -match 'DynamicWallpaper|mpv' } | Format-List TimeCreated, Message | Out-File "$Out\crashes.txt"
