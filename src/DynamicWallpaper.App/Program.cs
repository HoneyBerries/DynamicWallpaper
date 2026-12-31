namespace DynamicWallpaper.App;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // The tray menu and message boxes follow the theme chosen in settings.
        Application.SetColorMode(ColorModeFor(AppSettings.Load(AppPaths.SettingsFile).Theme));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log.Write("Error: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Fatal: " + e.ExceptionObject);

        using var single = new Mutex(true, "DynamicWallpaper.SingleInstance", out bool first);
        if (!first)
        {
            // Ask the running copy to show its settings. This also works when its tray icon is hidden.
            if (EventWaitHandle.TryOpenExisting(AppPaths.OpenEvent, out var open))
                using (open) open.Set();
            return;
        }

        Log.Write($"Started on Windows {Environment.OSVersion.Version}; monitors: " +
                  string.Join(", ", Screen.AllScreens.Select(s => s.Bounds.ToString())));

        if (args.Contains("--test")) DesktopTest.Run();
        else Application.Run(new TrayApp(!args.Contains("--background"), args.Contains("--show-menu")));
    }

    public static SystemColorMode ColorModeFor(string theme) => theme switch
    {
        "Light" => SystemColorMode.Classic,
        "Dark" => SystemColorMode.Dark,
        _ => SystemColorMode.System,
    };
}
