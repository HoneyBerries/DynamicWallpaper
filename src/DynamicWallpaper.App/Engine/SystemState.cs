using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DynamicWallpaper.App.Engine;

/// <summary>What the PC is doing, as far as pausing cares.</summary>
internal sealed class SystemState : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus { public byte AcLine, BatteryFlag, Percent, SaverOn; public int Life, FullLife; }

    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    HashSet<string> running = new(StringComparer.OrdinalIgnoreCase);
    DateTime nextProcessScan;

    public bool Locked { get; private set; }

    /// <summary>Raised after unlocking or waking from sleep, on the thread that created this.</summary>
    public event Action? Woke;

    public SystemState()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerChanged;
    }

    void OnPowerChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Woke?.Invoke();
    }

    void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) Locked = true;
        else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect)
        {
            Locked = false;
            Woke?.Invoke();
        }
    }

    public PauseInputs Read(PauseSettings settings, bool manuallyPaused)
    {
        GetSystemPowerStatus(out var power);
        bool appMatched = false;
        if (settings.Apps.Count > 0)
        {
            // Listing processes is comparatively slow, so do it less often than the other checks.
            if (settings.Apps.Any(r => !r.OnlyWhenFocused) && DateTime.UtcNow >= nextProcessScan)
            {
                nextProcessScan = DateTime.UtcNow.AddSeconds(2);
                var all = Process.GetProcesses();
                running = all.Select(p => p.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var p in all) p.Dispose();
            }
            appMatched = AppRules.Matches(settings.Apps, running,
                settings.Apps.Any(r => r.OnlyWhenFocused) ? FocusedProcess() : "");
        }
        return new PauseInputs(manuallyPaused, Locked,
            OnBattery: power.AcLine == 0,
            BatterySaver: power.SaverOn == 1,
            RemoteDesktop: SystemInformation.TerminalServerSession,
            FullScreenApp: settings.OnFullScreen && Visibility.ExclusiveFullScreen(),
            AppRuleMatched: appMatched);
    }

    static string FocusedProcess()
    {
        Native.GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return ""; }
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerChanged;
    }
}
