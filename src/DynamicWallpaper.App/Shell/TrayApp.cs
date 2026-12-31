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
    readonly RegisteredWaitHandle reloadWait;
    readonly CommandPipe commands;
    AppSettings? current;

    public TrayApp(bool showSettings, bool showMenu, AppCommand? command)
    {
        tray = new TrayIcon(ShowSettings, source => SetWallpaper(source, 0), engine, ExitThread);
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
        reloadWait = ThreadPool.RegisterWaitForSingleObject(reload, (_, _) => ui.Post(_ => Load(), null), null, Timeout.Infinite, false);

        Prepare();
        Load();
        commands = new CommandPipe(received => ui.Post(_ => Run(received), null));
        if (command is not null) Run(command);
        if (showSettings) ShowSettings();
        if (showMenu) tray.ShowMenu();
    }

    // Things to put right before the first wallpaper starts.
    static void Prepare()
    {
        try
        {
            SettingsFile.CreateIfMissing(AppPaths.SettingsFile, Path.Combine(AppContext.BaseDirectory, "samples"));
            ShellIntegration.PointAt(Environment.ProcessPath!);
            WebProfiles.Prune(SettingsFile.Load(AppPaths.SettingsFile));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Write("Preparing failed: " + e.Message);
        }
    }

    void Run(AppCommand command)
    {
        switch (command.Kind)
        {
            case CommandKind.Open: ShowSettings(); break;
            case CommandKind.Set: SetWallpaper(command.Source!, command.Monitor); break;
            case CommandKind.Pause: engine.ManuallyPaused = true; break;
            case CommandKind.Resume: engine.ManuallyPaused = false; break;
            case CommandKind.TogglePause: engine.ManuallyPaused = !engine.ManuallyPaused; break;
            case CommandKind.Mute: engine.Muted = true; break;
            case CommandKind.Unmute: engine.Muted = false; break;
            case CommandKind.Next: engine.NextWallpaper(); break;
            case CommandKind.Quit: ExitThread(); break;
        }
    }

    // From the tray menu, "--set" and File Explorer's right-click menu.
    void SetWallpaper(string source, int monitor)
    {
        // Checked before saving, so that a mistake does not replace the wallpaper in use.
        if (PlayerFactory.Problem(source) is { } problem)
        {
            Log.Write(problem);
            tray.Warn(problem);
            return;
        }
        var screens = Screen.AllScreens;
        var target = monitor >= 1 && monitor <= screens.Length ? screens[monitor - 1].DeviceName : AppSettings.AllMonitors;
        try
        {
            SettingsFile.Update(AppPaths.SettingsFile, settings =>
            {
                settings.Add(source);
                settings.SetWallpaper(target, source);
            }, current);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write("Could not save: " + e.Message);
            tray.Warn("Could not save the new wallpaper.");
            return;
        }
        Load();
    }

    void Load()
    {
        var settings = current = SettingsFile.Load(AppPaths.SettingsFile, current);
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
        commands.Dispose();
        reloadWait.Unregister(null);
        reload.Dispose();
        rebuild.Dispose();
        watcher.Dispose();
        hotkeys.Dispose();
        engine.Dispose();
        tray.Dispose();
        base.ExitThreadCore();
    }
}
