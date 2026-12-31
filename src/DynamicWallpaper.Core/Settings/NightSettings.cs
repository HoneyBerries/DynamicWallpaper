namespace DynamicWallpaper.Core;

/// <summary>A different wallpaper for the night, on every monitor without one of its own.</summary>
public sealed class NightSettings
{
    public bool Enabled { get; set; }
    public string Source { get; set; } = "";
    public TimeOnly From { get; set; } = new(19, 0);
    public TimeOnly Until { get; set; } = new(7, 0);

    /// <summary>True when the night wallpaper is the one to show. The night may run past midnight.</summary>
    public bool IsNow(TimeOnly time) => Enabled && Source.Length > 0 && time.IsBetween(From, Until);
}
