# Screen capture, checks, log watching, and configuring and starting the app.
# Uses $App, $Out, $config and $log from smoke-test.ps1.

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

# True if the desktop is changing. If it seems not to be, looks once more with the desktop cleared, in
# case a pop-up was in the way: a frozen wallpaper stays frozen however often it is looked at.
function Moves($seconds) {
    if ((Changes $seconds) -gt 5) { return $true }
    Desktop
    (Changes $seconds) -gt 5
}

# True if some two-second look shows no change at all. A moving wallpaper changes in every one of them,
# while a pop-up of the build machine's own disturbs only one.
function StandsStill { foreach ($try in 1..3) { if ((Changes 2) -eq 0) { return $true } }; return $false }

# The ARM image opens a WSL window of its own now and then, over the desktop or taking the keyboard.
function ClosePopups { Get-Process wsl -ErrorAction SilentlyContinue | Stop-Process -Force }
function MinimizeAll { (New-Object -ComObject Shell.Application).MinimizeAll() }
# Shows the bare desktop. Escape closes the Start menu if Windows opened it.
function Desktop { ClosePopups; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); MinimizeAll; Start-Sleep 3 }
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
# Says which window has the keyboard, for the results.
function Describe($window) {
    $process = 0
    [Smoke.User32]::GetWindowThreadProcessId($window, [ref]$process) | Out-Null
    $class = New-Object System.Text.StringBuilder 256
    [Smoke.User32]::GetClassName($window, $class, 256) | Out-Null
    "$window $class ($((Get-Process -Id $process -ErrorAction SilentlyContinue).ProcessName))"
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
    foreach ($name in 'DynamicWallpaper', 'mpv') {
        $all = Get-Process $name -ErrorAction SilentlyContinue
        if (-not $all) { continue }
        $memory = [math]::Round(($all | Measure-Object WorkingSet64 -Sum).Sum / 1MB)
        $cpu = CpuUse $name 4
        Note "  usage: $name x$(@($all).Count): $memory MB, $cpu CPU seconds in 4 s"
    }
}

# True if mpv is playing this file.
function Playing($file) { [bool](Get-CimInstance Win32_Process -Filter "Name = 'mpv.exe'" | Where-Object { "$($_.CommandLine)".Contains($file) }) }

function Configure($source, $theme, $extra) {
    $settings = @{
        Monitors = @{ '*' = $source }
        Library = @(@{ Source = $video; Name = 'Colour bars' }, @{ Source = $second; Name = 'Fractal' }, @{ Source = $picture; Name = 'Still' })
        Pause = @{ WhenCovered = $false; OnBattery = $false; OnRemoteDesktop = $false; OnFullScreen = $false }
        Theme = $theme
    }
    if ($extra) { foreach ($key in $extra.Keys) { $settings[$key] = $extra[$key] } }
    $settings | ConvertTo-Json -Depth 5 | Set-Content "$config\settings.json"
}
# The settings file, once whoever changed it has had time to save.
function ReadSettings { Start-Sleep 1; Get-Content "$config\settings.json" -Raw | ConvertFrom-Json }

# Runs the app with these arguments. If a copy is running already, that one carries them out.
function Tell($arguments) { Start-Process "$App\DynamicWallpaper.exe" -ArgumentList $arguments }
function StartApp {
    $before = LogCount 'Desktop: attached'
    Tell '--background'
    Check (WaitLog 'Desktop: attached' $before 60) "a player attached to the desktop"
    Start-Sleep 4
}
# Presses the pause shortcut and waits for the log line it should cause.
function PressPause($pattern, $what) {
    $before = LogCount $pattern
    [System.Windows.Forms.SendKeys]::SendWait('^%+p')
    Check (WaitLog $pattern $before 8) $what
}
