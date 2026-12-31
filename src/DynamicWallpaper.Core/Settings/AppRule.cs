namespace DynamicWallpaper.Core;

/// <summary>Pause while this program is running, or only while it is the active window.</summary>
public sealed class AppRule
{
    public string Process { get; set; } = "";
    public bool OnlyWhenFocused { get; set; }
}
