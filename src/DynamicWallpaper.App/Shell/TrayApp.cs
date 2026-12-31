using Microsoft.Win32;

namespace DynamicWallpaper.App.Shell;

/// <summary>Connects the engine to the tray icon, shortcuts, the settings program and Windows events.</summary>
internal sealed class TrayApp : ApplicationContext
{
    readonly WallpaperEngine engine = new();
    readonly TrayIcon tray;
    readonly Hotkeys hotkeys;
    readonly ShellWatcher watcher;
    readonly System.Windows.Forms.Timer rebuild = new() { Interval = 2000 };
    readonly EventWaitHandle reload = new(false, EventResetMode.AutoReset, AppPaths.ReloadEvent);
    readonly EventWaitHandle open = new(false, EventResetMode.AutoReset, AppPaths.OpenEvent);
    readonly RegisteredWaitHandle reloadWait, openWait;
    AppSettings? current;

    public TrayApp(bool showSettings, bool showMenu = false)
    {
        tray = new TrayIcon(ShowSettings, engine, ExitThread);
        engine.Problem += message =>
        {
            Log.Write(message);
            tray.Warn(message);
        };
        hotkeys = new Hotkeys(key =>
        {
            if (key == Keys.P) engine.ManuallyPaused = !engine.ManuallyPaused;
            else if (key == Keys.M) engine.Muted = !engine.Muted;
            else engine.NextWallpaper();
        });

        // Explorer restarts and monitor changes arrive in bursts, so rebuild once things settle.
        rebuild.Tick += (_, _) => { rebuild.Stop(); engine.Restart(); };
        watcher = new ShellWatcher(ScheduleRebuild);
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        // These signals come from other processes; come back to this thread to act on them.
        var ui = SynchronizationContext.Current!;
        reloadWait = Listen(reload, () => ui.Post(_ => Load(), null));
        openWait = Listen(open, () => ui.Post(_ => ShowSettings(), null));

        RepairStartupEntry();
        WebProfiles.Prune(AppSettings.Load(AppPaths.SettingsFile));
        Load();
        if (showSettings) ShowSettings();
        if (showMenu) tray.ShowMenu();
    }

    // The app is portable: after it is moved or a new build is unzipped elsewhere, start this copy at sign-in.
    static void RepairStartupEntry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppPaths.StartupKey, writable: true);
            var wanted = AppPaths.StartupCommand(Environment.ProcessPath!);
            if (key?.GetValue(AppPaths.StartupValue) is string current && current != wanted) key.SetValue(AppPaths.StartupValue, wanted);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Write("Could not update the start-up entry: " + e.Message);
        }
    }

    static RegisteredWaitHandle Listen(EventWaitHandle handle, Action action) =>
        ThreadPool.RegisterWaitForSingleObject(handle, (_, _) => action(), null, Timeout.Infinite, false);

    void Load()
    {
        var settings = current = AppSettings.Load(AppPaths.SettingsFile, current);
        Application.SetColorMode(Program.ColorModeFor(settings.Theme));
        tray.Update(settings);
        hotkeys.Enabled = settings.Hotkeys;
        engine.Apply(settings);
    }

    void OnDisplayChanged(object? sender, EventArgs e) => ScheduleRebuild();

    void ScheduleRebuild()
    {
        rebuild.Stop();
        rebuild.Start();
    }

    void ShowSettings()
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "settings", "DynamicWallpaper.Settings.exe");
        try { System.Diagnostics.Process.Start(exe)?.Dispose(); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            Log.Write("Could not open settings: " + e.Message);
            tray.Warn("The settings program is missing: " + exe);
        }
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        reloadWait.Unregister(null);
        openWait.Unregister(null);
        reload.Dispose();
        open.Dispose();
        rebuild.Dispose();
        watcher.Dispose();
        hotkeys.Dispose();
        engine.Dispose();
        tray.Dispose();
        base.ExitThreadCore();
    }
}
