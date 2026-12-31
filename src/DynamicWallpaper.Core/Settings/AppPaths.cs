namespace DynamicWallpaper.Core;

/// <summary>What the tray app and the settings program share.</summary>
public static class AppPaths
{
    /// <summary>The settings program sets this event after saving, so the tray app applies the changes.</summary>
    public const string ReloadEvent = "DynamicWallpaper.Reload";

    /// <summary>A second copy of the tray app sets this so that the running one opens its settings.</summary>
    public const string OpenEvent = "DynamicWallpaper.Open";

    /// <summary>Logs, browser profiles and other files that can be recreated.</summary>
    public static string DataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DynamicWallpaper");

    /// <summary>A short name for a wallpaper that is safe to use in file names.</summary>
    public static string Key(string source)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source.ToLowerInvariant()));
        return Convert.ToHexString(hash, 0, 8);
    }

    /// <summary>Where the preview picture of a wallpaper is kept, once a player has made one.</summary>
    public static string ThumbnailFile(string source) => Path.Combine(DataFolder, "thumbnails", Key(source) + ".png");

    /// <summary>The registry key and value that start the tray app at sign-in.</summary>
    public const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run", StartupValue = "DynamicWallpaper";

    public static string StartupCommand(string trayExe) => $"\"{trayExe}\" --background";

    public static string SettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicWallpaper", "settings.json");
}
