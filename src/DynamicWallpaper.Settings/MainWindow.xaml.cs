using DynamicWallpaper.Settings.Pages;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DynamicWallpaper.Settings;

public sealed partial class MainWindow : Window
{
    public const string WindowTitle = "Dynamic Wallpaper";

    readonly IntPtr hwnd;
    readonly Microsoft.UI.Dispatching.DispatcherQueueTimer fileWatch;
    bool stale;

    public MainWindow()
    {
        InitializeComponent();
        Title = WindowTitle;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "app.ico"));
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        Pickers.Window = hwnd;
        FitToScreen(1040, 720);

        Root.ActualThemeChanged += (_, _) => ThemeTitleBar();
        ApplyTheme(SettingsStore.Current.Theme);

        SettingsStore.Failed += ShowError;
        // A number still being typed counts, even if the window is closed straight away.
        AppWindow.Closing += (_, _) => (Pages.Content as PlaylistPage)?.CommitTyping();
        Closed += (_, _) => { fileWatch.Stop(); SettingsStore.FlushPending(); };
        // The tray app writes the file too (the right-click menu, the command line). Show that here at once,
        // so that the next change made in this window does not undo it.
        fileWatch = DispatcherQueue.CreateTimer();
        fileWatch.Interval = TimeSpan.FromMilliseconds(500);
        fileWatch.Tick += (_, _) =>
        {
            stale |= SettingsStore.ReloadIfChangedElsewhere();
            // Not while something is being chosen for the page, or the answer would go to a page no longer shown.
            if (!stale || Pages.Content is not { } page || page is LibraryPage { Choosing: true }) return;
            stale = false;
            Pages.Navigate(page.GetType());
        };
        fileWatch.Start();

        // "--page name" opens a particular page.
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "--page");
        var wanted = at >= 0 && at + 1 < args.Length ? args[at + 1] : "library";
        Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string)i.Tag == wanted)
                                  ?? Navigation.MenuItems[0];
    }

    public void ShowError(string message)
    {
        Error.Message = message;
        Error.IsOpen = true;
    }

    /// <summary>"System", "Light" or "Dark".</summary>
    public void ApplyTheme(string theme)
    {
        Root.RequestedTheme = theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ThemeTitleBar();
    }

    // The title bar is drawn by Windows, so it has to be told about the theme separately.
    void ThemeTitleBar()
    {
        int dark = Root.ActualTheme == ElementTheme.Dark ? 1 : 0;
        Native.DwmSetWindowAttribute(hwnd, 20 /* immersive dark mode */, ref dark, sizeof(int));
    }

    // Sized for the screen's scaling, but never larger than the space above the taskbar.
    void FitToScreen(int width, int height)
    {
        double scale = Native.GetDpiForWindow(hwnd) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int w = Math.Min((int)(width * scale), area.Width), h = Math.Min((int)(height * scale), area.Height);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    void PageChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var page = (args.SelectedItem as NavigationViewItem)?.Tag switch
        {
            "playlist" => typeof(PlaylistPage),
            "performance" => typeof(PerformancePage),
            "general" => typeof(GeneralPage),
            _ => typeof(LibraryPage),
        };
        SettingsStore.FlushPending();
        Pages.Navigate(page);
    }
}
