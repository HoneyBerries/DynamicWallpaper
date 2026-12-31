namespace DynamicWallpaper.Core;

/// <summary>What the tray app and the settings program share.</summary>
public static class AppPaths
{
    /// <summary>The settings program sets this event after saving, so the tray app applies the changes.</summary>
    public const string ReloadEvent = "DynamicWallpaper.Reload";

    /// <summary>A second copy of the tray app sets this so that the running one opens its settings.</summary>
    public const string OpenEvent = "DynamicWallpaper.Open";

    public static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicWallpaper", "settings.json");
}
