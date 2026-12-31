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
