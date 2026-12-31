namespace DynamicWallpaper.Core;

/// <summary>Pause while this program is running, or only while it is the active window.</summary>
public sealed class AppRule
{
    public string Process { get; set; } = "";
    public bool OnlyWhenFocused { get; set; }
}

public sealed class PauseSettings
{
    public bool WhenCovered { get; set; } = true;
    public double CoverThreshold { get; set; } = 0.95;
    public bool AllMonitors { get; set; }
    public bool OnFullScreen { get; set; } = true;
    public bool OnBattery { get; set; } = true;
    public bool OnBatterySaver { get; set; } = true;
    public bool OnRemoteDesktop { get; set; } = true;
    /// <summary>Close the player instead of freezing it, to free memory.</summary>
    public bool StopInsteadOfPause { get; set; }
    public List<AppRule> Apps { get; set; } = new();
}
