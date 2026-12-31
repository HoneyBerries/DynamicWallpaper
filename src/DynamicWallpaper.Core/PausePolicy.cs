namespace DynamicWallpaper.Core;

public sealed record PauseInputs(
    bool ManuallyPaused,
    bool SessionLocked,
    bool OnBattery,
    bool FullScreenApp,
    double CoveredFraction);

public static class PausePolicy
{
    public static bool ShouldPause(PauseInputs s, AppSettings settings) =>
        s.ManuallyPaused
        || s.SessionLocked
        || (settings.PauseOnBattery && s.OnBattery)
        || (settings.PauseWhenCovered && (s.FullScreenApp || s.CoveredFraction >= settings.CoverThreshold));
}
