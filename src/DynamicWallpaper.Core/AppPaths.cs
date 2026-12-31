namespace DynamicWallpaper.Core;

/// <summary>What the tray app and the settings program share.</summary>
public static class AppPaths
{
    /// <summary>The settings program sets this event after saving, so the tray app reloads.</summary>
    public const string ReloadEvent = "DynamicWallpaper.Reload";

    public static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicWallpaper", "settings.json");
}
