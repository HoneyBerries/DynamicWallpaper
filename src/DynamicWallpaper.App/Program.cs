namespace DynamicWallpaper.App;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // The tray menu and message boxes follow the theme chosen in settings.
        Application.SetColorMode(ColorModeFor(SettingsFile.Load(AppPaths.SettingsFile).Theme));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("Error: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Fatal: " + e.ExceptionObject);

        // The desktop test runs by itself, whether or not the app is running.
        if (args.Contains("--test"))
        {
            DesktopTest.Run();
            return;
        }

        var command = AppCommand.Parse(args);
        using var single = new Mutex(true, "DynamicWallpaper.SingleInstance", out bool first);
        if (!first)
        {
            // With no command, ask the running copy to show its settings. This also works when its tray icon is hidden.
            // A start in the background asks for nothing.
            var message = command ?? (args.Contains("--background") ? null : new(CommandKind.Open));
            if (message is not null && (CommandPipe.Send(message) || message.Kind == CommandKind.Quit)) return;

            // It may be on its way out: no longer listening, but still closing its players. Then take its place.
            try { if (!single.WaitOne(10000)) return; }
            catch (AbandonedMutexException) { }
        }
        if (command?.Kind == CommandKind.Quit) return;

        Log.Write($"Started on Windows {Environment.OSVersion.Version}; monitors: " +
                  string.Join(", ", Screen.AllScreens.Select(s => s.Bounds.ToString())));

        Application.Run(new TrayApp(!args.Contains("--background") && command is null, args.Contains("--show-menu"), command));
    }

    public static SystemColorMode ColorModeFor(string theme) => theme switch
    {
        "Light" => SystemColorMode.Classic,
        "Dark" => SystemColorMode.Dark,
        _ => SystemColorMode.System,
    };
}
