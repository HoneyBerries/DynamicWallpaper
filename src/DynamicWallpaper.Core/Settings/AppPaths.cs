namespace DynamicWallpaper.Core;

/// <summary>What the tray app and the settings program share.</summary>
public static class AppPaths
{
    /// <summary>The settings program sets this event after saving, so the tray app applies the changes.</summary>
    public const string ReloadEvent = "DynamicWallpaper.Reload";

    /// <summary>Logs and other files that can be recreated.</summary>
    public static string DataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicWallpaper");

    public static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicWallpaper", "settings.json");
}
