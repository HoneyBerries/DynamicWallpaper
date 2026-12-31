# Finds and uses controls through UI Automation, the interface screen readers use.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

function Condition($property, $value) { New-Object System.Windows.Automation.PropertyCondition($property, $value) }

# The first control with this name and type, waiting a while for it. Either may be left out.
function Element($parent, $name, $type, $seconds = 10) {
    $parts = @()
    if ($name) { $parts += Condition ([System.Windows.Automation.AutomationElement]::NameProperty) ([string]$name) }
    if ($type) { $parts += Condition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty) ([System.Windows.Automation.ControlType]::$type) }
    $wanted = if ($parts.Count -eq 1) { $parts[0] } else { New-Object System.Windows.Automation.AndCondition([System.Windows.Automation.Condition[]]$parts) }
    for ($i = 0; $i -lt $seconds * 2; $i++) {
        $found = if ($parent) { $parent.FindFirst([System.Windows.Automation.TreeScope]::Subtree, $wanted) }
        if ($found) { return $found }
        Start-Sleep -Milliseconds 500
    }
    Note "FAILED: no $type called '$name' in the window"
}

function SettingsWindow {
    $wanted = Condition ([System.Windows.Automation.AutomationElement]::NameProperty) 'Dynamic Wallpaper'
    for ($i = 0; $i -lt 80; $i++) {
        $window = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $wanted)
        if ($window) { return $window }
        Start-Sleep -Milliseconds 500
    }
}
# The first top-level window of a program, such as its open tray menu.
function ProcessWindow($name) {
    $process = Get-Process $name -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $process) { return }
    $wanted = Condition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty) $process.Id
    [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, $wanted)
}
# Running the app again brings the settings window back.
function OpenSettings { Start-Process "$App\DynamicWallpaper.exe"; Start-Sleep 5; SettingsWindow }

function UsePattern($element, $pattern, $action) {
    if (-not $element) { return }
    try { & $action $element.GetCurrentPattern($pattern::Pattern) }
    catch { Note "FAILED: could not use '$($element.Current.Name)': $_" }
    Start-Sleep 1
}
# Scrolls a control into view, for the screenshot.
function Reveal($element) { if ($element) { try { $element.SetFocus() } catch { } ; Start-Sleep 1 } }
function ScrollToEnd($window) {
    $scrollable = Condition ([System.Windows.Automation.AutomationElement]::IsScrollPatternAvailableProperty) $true
    foreach ($area in $window.FindAll([System.Windows.Automation.TreeScope]::Subtree, $scrollable)) {
        $scroll = $area.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
        if ($scroll.Current.VerticallyScrollable) { $scroll.SetScrollPercent(-1, 100) }
    }
    Start-Sleep 1
}
function Press($element) { UsePattern $element ([System.Windows.Automation.InvokePattern]) { param($p) $p.Invoke() } }
function Choose($element) { UsePattern $element ([System.Windows.Automation.SelectionItemPattern]) { param($p) $p.Select() } }
function Flip($element) { UsePattern $element ([System.Windows.Automation.TogglePattern]) { param($p) $p.Toggle() } }
function Expand($element) { UsePattern $element ([System.Windows.Automation.ExpandCollapsePattern]) { param($p) $p.Expand() } }
function TypeInto($element, $text) { UsePattern $element ([System.Windows.Automation.ValuePattern]) { param($p) $p.SetValue($text) } }
