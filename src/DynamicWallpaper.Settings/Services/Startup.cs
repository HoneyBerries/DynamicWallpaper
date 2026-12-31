using Microsoft.Win32;

namespace DynamicWallpaper.Settings.Services;

internal static class Startup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue("DynamicWallpaper") is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (value) key.SetValue("DynamicWallpaper", $"\"{SettingsStore.TrayApp}\" --background");
            else key.DeleteValue("DynamicWallpaper", false);
        }
    }
}
