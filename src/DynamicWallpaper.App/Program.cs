using DynamicWallpaper.Core;
using Microsoft.Win32;

namespace DynamicWallpaper.App;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("Error: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Fatal: " + e.ExceptionObject);

        using var single = new Mutex(true, "DynamicWallpaper.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("Dynamic Wallpaper is already running. Look for its icon near the clock.", "Dynamic Wallpaper");
            return;
        }

        Log.Write($"Started on Windows {Environment.OSVersion.Version}; monitors: " +
                  string.Join(", ", Screen.AllScreens.Select(s => s.Bounds.ToString())));

        if (args.Contains("--test")) DesktopTest.Run();
        else Application.Run(new TrayApp(showSettings: !args.Contains("--background")));
    }
}

internal sealed class TrayApp : ApplicationContext
{
    readonly WallpaperManager manager;
    readonly ShellWatcher watcher;
    readonly NotifyIcon tray;
    readonly System.Windows.Forms.Timer rebuild = new() { Interval = 2000 };
    readonly EventWaitHandle reload = new(false, EventResetMode.AutoReset, AppPaths.ReloadEvent);
    readonly RegisteredWaitHandle reloadWait;

    public TrayApp(bool showSettings)
    {
        manager = new WallpaperManager(AppSettings.Load(AppPaths.SettingsFile));

        var pause = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => manager.ManuallyPaused = pause.Checked;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add(pause);
        menu.Items.Add("Reload wallpapers", null, (_, _) => manager.Reload());
        menu.Items.Add("Open log folder", null, (_, _) =>
            System.Diagnostics.Process.Start("explorer.exe", $"\"{Log.Folder}\""));
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "Dynamic Wallpaper", Visible = true, ContextMenuStrip = menu };
        tray.DoubleClick += (_, _) => ShowSettings();
        manager.Problem += message =>
        {
            Log.Write(message);
            tray.ShowBalloonTip(5000, "Dynamic Wallpaper", message, ToolTipIcon.Warning);
        };

        // Explorer restarts and monitor changes arrive in bursts, so rebuild once things settle.
        rebuild.Tick += (_, _) => { rebuild.Stop(); manager.Reload(); };
        watcher = new ShellWatcher(ScheduleRebuild);
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        // The settings program signals from its own process; come back to this thread to act on it.
        var ui = SynchronizationContext.Current!;
        reloadWait = ThreadPool.RegisterWaitForSingleObject(reload, (_, _) => ui.Post(_ =>
        {
            manager.Settings = AppSettings.Load(AppPaths.SettingsFile);
            manager.Reload();
        }, null), null, Timeout.Infinite, false);

        manager.Reload();
        if (showSettings) ShowSettings();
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
            tray.ShowBalloonTip(5000, "Dynamic Wallpaper", "The settings program is missing: " + exe, ToolTipIcon.Warning);
        }
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        reloadWait.Unregister(null);
        reload.Dispose();
        rebuild.Dispose();
        watcher.Dispose();
        manager.Dispose();
        tray.Visible = false;
        tray.Dispose();
        base.ExitThreadCore();
    }
}
