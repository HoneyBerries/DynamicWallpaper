namespace DynamicWallpaper.Core;

/// <summary>A different wallpaper for the night, on every monitor without one of its own.</summary>
public sealed class NightSettings
{
    public bool Enabled { get; set; }
    public string Source { get; set; } = "";
    public TimeOnly From { get; set; } = new(19, 0);
    public TimeOnly Until { get; set; } = new(7, 0);

    /// <summary>True when the night wallpaper is the one to show. The night may run past midnight.</summary>
    /// <param name="now">The time of day; the clock's when left out.</param>
    public bool IsNow(TimeOnly? now = null) =>
        Enabled && Source.Length > 0 && (now ?? TimeOnly.FromDateTime(DateTime.Now)).IsBetween(From, Until);
}
