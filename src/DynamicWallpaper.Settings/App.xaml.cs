using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;

namespace DynamicWallpaper.Settings;

public partial class App : Application
{
    static Mutex? single;
    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        Log.FileName = "settings.log";
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Log.Write(e.Exception.ToString());
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        single = new Mutex(true, "DynamicWallpaper.Settings.SingleInstance", out bool first);
        if (!first)
        {
            var existing = Native.FindWindow(null, MainWindow.WindowTitle);
            if (Native.IsIconic(existing)) Native.ShowWindow(existing, 9); // restore, but leave a maximised window alone
            Native.SetForegroundWindow(existing);
            Exit();
            return;
        }
        try
        {
            MainWindow = new MainWindow();
            MainWindow.Activate();
        }
        catch (Exception e)
        {
            // Without a window the process would linger unseen and stop settings from ever opening again.
            Log.Write(e.ToString());
            Environment.Exit(1);
        }
    }
}
