namespace DynamicWallpaper.Core;

public sealed record PauseInputs(
    bool ManuallyPaused = false,
    bool SessionLocked = false,
    bool OnBattery = false,
    bool BatterySaver = false,
    bool RemoteDesktop = false,
    bool FullScreenApp = false,
    bool AppRuleMatched = false,
    double CoveredFraction = 0);

public static class PausePolicy
{
    /// <summary>Why the wallpaper should be paused, or null if it should play.</summary>
    public static string? Reason(PauseInputs s, PauseSettings p)
    {
        if (s.ManuallyPaused) return "paused by you";
        if (s.SessionLocked) return "the PC is locked";
        if (s.AppRuleMatched) return "an app rule";
        if (p.OnBattery && s.OnBattery) return "on battery";
        if (p.OnBatterySaver && s.BatterySaver) return "battery saver";
        if (p.OnRemoteDesktop && s.RemoteDesktop) return "remote desktop";
        if (p.OnFullScreen && s.FullScreenApp) return "a full screen app";
        if (p.WhenCovered && s.CoveredFraction >= p.CoverThreshold) return "covered by windows";
        return null;
    }
}
