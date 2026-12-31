namespace DynamicWallpaper.Core;

/// <summary>Changes the wallpaper on a timer on every monitor without a wallpaper of its own.</summary>
public sealed class PlaylistSettings
{
    public bool Enabled { get; set; }
    public int IntervalMinutes { get; set; } = 15;
    public bool Shuffle { get; set; }
    public List<string> Items { get; set; } = new();
}
