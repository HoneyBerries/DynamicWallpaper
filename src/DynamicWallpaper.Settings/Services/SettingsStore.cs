using System.Diagnostics;
using DynamicWallpaper.Core;
using Microsoft.UI.Dispatching;

namespace DynamicWallpaper.Settings.Services;

/// <summary>The one copy of the settings that every page edits. Changes are saved shortly after they are made.</summary>
internal static class SettingsStore
{
    static DispatcherQueueTimer? delay;

    public static AppSettings Current { get; private set; } = SettingsFile.Load(AppPaths.SettingsFile);

    static DateTime seen = Stamp();
    static DateTime Stamp() => File.GetLastWriteTimeUtc(AppPaths.SettingsFile);

    /// <summary>Raised with a message when saving fails.</summary>
    public static event Action<string>? Failed;

    // The tray app sits one folder above this program.
    public static string TrayApp => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "DynamicWallpaper.exe"));

    /// <summary>Saves after a short pause, so that dragging a slider does not save dozens of times.</summary>
    public static void Changed()
    {
        if (delay is null)
        {
            delay = DispatcherQueue.GetForCurrentThread().CreateTimer();
            delay.Interval = TimeSpan.FromMilliseconds(400);
            delay.IsRepeating = false;
            delay.Tick += (_, _) => Flush();
        }
        delay.Stop();
        delay.Start();
    }

    /// <summary>Saves now and tells the tray app, starting it if it is not running.</summary>
    public static void Flush()
    {
        delay?.Stop();
        try
        {
            seen = SettingsFile.Save(Current, AppPaths.SettingsFile);
            if (EventWaitHandle.TryOpenExisting(AppPaths.ReloadEvent, out var reload))
                using (reload) reload.Set();
            else if (File.Exists(TrayApp))
                Process.Start(TrayApp, "--background")?.Dispose();
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Failed?.Invoke("Could not save your changes: " + e.Message);
        }
    }

    /// <summary>
    /// Reads the file again if the tray app changed it (from its menu, the right-click menu or the command
    /// line), so that the next save here does not undo that. Returns true when the pages need to be shown afresh.
    /// </summary>
    public static bool ReloadIfChangedElsewhere()
    {
        var stamp = Stamp();
        if (delay?.IsRunning == true || stamp == seen) return false;
        var loaded = SettingsFile.Load(AppPaths.SettingsFile, Current);
        if (loaded == Current) return false; // could not be read just now, so try again
        (seen, Current) = (stamp, loaded);
        return true;
    }

    /// <summary>Saves now only if a change is still waiting for its pause.</summary>
    public static void FlushPending()
    {
        if (delay?.IsRunning == true) Flush();
    }
}
