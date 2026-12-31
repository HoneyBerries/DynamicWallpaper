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
            Native.ShowWindow(existing, 9); // restore if minimised
            Native.SetForegroundWindow(existing);
            Exit();
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
