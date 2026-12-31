using Microsoft.UI.Xaml;

namespace DynamicWallpaper.Settings;

public partial class App : Application
{
    static Mutex? single;
    Window? window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        single = new Mutex(true, "DynamicWallpaper.Settings.SingleInstance", out bool first);
        if (!first)
        {
            Native.SetForegroundWindow(Native.FindWindow(null, MainWindow.WindowTitle));
            Exit();
            return;
        }
        window = new MainWindow();
        window.Activate();
    }
}
