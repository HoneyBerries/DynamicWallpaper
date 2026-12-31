using System.Diagnostics;
using DynamicWallpaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using Windows.Storage.Pickers;

namespace DynamicWallpaper.Settings;

public sealed partial class MainWindow : Window
{
    public const string WindowTitle = "Dynamic Wallpaper";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    sealed record Target(string Key, string Label) { public override string ToString() => Label; }

    readonly AppSettings settings = AppSettings.Load(AppPaths.SettingsFile);

    // The tray app sits one folder above this program.
    static string TrayApp => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "DynamicWallpaper.exe"));

    public MainWindow()
    {
        InitializeComponent();
        Title = WindowTitle;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        double scale = Native.GetDpiForWindow(hwnd) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(640 * scale), (int)(760 * scale)));

        Monitors.Items.Add(new Target(AppSettings.AllMonitors, "All monitors"));
        int n = 1;
        foreach (var m in Native.Monitors())
            Monitors.Items.Add(new Target(m.Device,
                $"Monitor {n++} ({m.Monitor.Right - m.Monitor.Left}x{m.Monitor.Bottom - m.Monitor.Top}{((m.Flags & 1) != 0 ? ", main" : "")})"));
        Monitors.SelectedIndex = 0;

        Covered.IsOn = settings.PauseWhenCovered;
        Threshold.Value = Math.Round(settings.CoverThreshold * 100);
        AllMonitors.IsOn = settings.PauseAllMonitors;
        Battery.IsOn = settings.PauseOnBattery;
        Scripts.IsOn = settings.AllowWebScripts;
        Internet.IsOn = settings.AllowWebInternet;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            Startup.IsOn = key?.GetValue("DynamicWallpaper") is not null;
        Navigation.SelectedItem = Navigation.MenuItems[0];
    }

    void PageChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        bool wallpaper = (args.SelectedItem as NavigationViewItem)?.Tag as string != "settings";
        WallpaperPage.Visibility = wallpaper ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = wallpaper ? Visibility.Collapsed : Visibility.Visible;
        Message.IsOpen = false;
    }

    string Key => ((Target)Monitors.SelectedItem).Key;

    void MonitorChanged(object sender, SelectionChangedEventArgs e)
    {
        settings.Monitors.TryGetValue(Key, out var w);
        Source.Text = w?.Source ?? "";
        Volume.Value = Math.Clamp(w?.Volume ?? 0, 0, 100);
    }

    async void ChooseFile(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            foreach (var extension in WallpaperSource.VideoExtensions.Concat([".html", ".htm"]))
                picker.FileTypeFilter.Add(extension);
            var file = await picker.PickSingleFileAsync();
            if (file is not null) Source.Text = file.Path;
        }
        catch (Exception ex) { Show("Could not open the file picker: " + ex.Message, InfoBarSeverity.Error); }
    }

    void ApplyWallpaper(object sender, RoutedEventArgs e)
    {
        var value = Source.Text.Trim().Trim('"');
        if (WallpaperSource.Classify(value) == WallpaperKind.Unknown)
        {
            Show("Choose a video, a picture, an .html file or a web address.", InfoBarSeverity.Warning);
            return;
        }
        SetWallpaper(value);
    }

    void RemoveWallpaper(object sender, RoutedEventArgs e)
    {
        Source.Text = "";
        SetWallpaper("");
    }

    void SetWallpaper(string value)
    {
        // Choosing or removing for "All monitors" replaces the per-monitor choices.
        if (Key == AppSettings.AllMonitors) settings.Monitors.Clear();
        else settings.Monitors.Remove(Key);
        if (value.Length > 0) settings.Monitors[Key] = new MonitorWallpaper { Source = value, Volume = (int)Volume.Value };
        Save();
    }

    void SaveSettings(object sender, RoutedEventArgs e)
    {
        settings.PauseWhenCovered = Covered.IsOn;
        settings.CoverThreshold = Threshold.Value / 100;
        settings.PauseAllMonitors = AllMonitors.IsOn;
        settings.PauseOnBattery = Battery.IsOn;
        settings.AllowWebScripts = Scripts.IsOn;
        settings.AllowWebInternet = Internet.IsOn;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (Startup.IsOn) key.SetValue("DynamicWallpaper", $"\"{TrayApp}\" --background");
            else key.DeleteValue("DynamicWallpaper", false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            Show("Could not change the startup setting: " + ex.Message, InfoBarSeverity.Error);
            return;
        }
        Save();
    }

    void Save()
    {
        try
        {
            settings.Save(AppPaths.SettingsFile);
            if (EventWaitHandle.TryOpenExisting(AppPaths.ReloadEvent, out var reload))
                using (reload) reload.Set();
            else if (File.Exists(TrayApp))
                Process.Start(TrayApp, "--background")?.Dispose();
            Show("Saved.", InfoBarSeverity.Success);
        }
        catch (Exception ex) { Show("Could not save: " + ex.Message, InfoBarSeverity.Error); }
    }

    void Show(string text, InfoBarSeverity severity)
    {
        Message.Message = text;
        Message.Severity = severity;
        Message.IsOpen = true;
    }
}
