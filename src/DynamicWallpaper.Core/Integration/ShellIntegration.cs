using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DynamicWallpaper.Core;

/// <summary>The registry entries, all for the current user only, that hook the app into Windows.</summary>
[SupportedOSPlatform("windows")]
public static class ShellIntegration
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "DynamicWallpaper";

    static IEnumerable<string> MenuKeys => WallpaperSource.VideoExtensions.Concat(WallpaperSource.PageExtensions)
        .Select(extension => $@"Software\Classes\SystemFileAssociations\{extension}\shell\{Name}");

    static string StartCommand(string trayExe) => $"\"{trayExe}\" --background";

    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is not null;
        }
    }

    public static void SetStartWithWindows(bool on, string trayExe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.SetValue(Name, StartCommand(trayExe));
        else key.DeleteValue(Name, false);
    }

    /// <summary>"Set as Dynamic Wallpaper" in File Explorer's right-click menu.</summary>
    public static bool HasExplorerMenu
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(MenuKeys.First());
            return key is not null;
        }
    }

    public static void SetExplorerMenu(bool on, string trayExe)
    {
        foreach (var path in MenuKeys)
        {
            if (!on)
            {
                Registry.CurrentUser.DeleteSubKeyTree(path, false);
                continue;
            }
            using var key = Registry.CurrentUser.CreateSubKey(path);
            key.SetValue(null, "Set as Dynamic Wallpaper");
            key.SetValue("Icon", trayExe);
            key.SetValue("MultiSelectModel", "Single"); // not offered for several files, where the last would win
            using var command = key.CreateSubKey("command");
            command.SetValue(null, $"\"{trayExe}\" --set \"%1\"");
        }
    }

    /// <summary>The app is portable: after it is moved, or a new build is unzipped elsewhere, use this copy.</summary>
    public static void PointAt(string trayExe)
    {
        if (StartsWithWindows) SetStartWithWindows(true, trayExe);
        if (HasExplorerMenu) SetExplorerMenu(true, trayExe);
    }
}
