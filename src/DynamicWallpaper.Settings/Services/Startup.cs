using DynamicWallpaper.Core;
using Microsoft.Win32;

namespace DynamicWallpaper.Settings.Services;

internal static class Startup
{
    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppPaths.StartupKey);
            return key?.GetValue(AppPaths.StartupValue) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppPaths.StartupKey);
            if (value) key.SetValue(AppPaths.StartupValue, AppPaths.StartupCommand(SettingsStore.TrayApp));
            else key.DeleteValue(AppPaths.StartupValue, false);
        }
    }
}
