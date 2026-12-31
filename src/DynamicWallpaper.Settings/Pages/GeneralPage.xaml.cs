using System.Diagnostics;
using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DynamicWallpaper.Settings.Pages;

public sealed partial class GeneralPage : Page
{
    static AppSettings Settings => SettingsStore.Current;

    bool loading = true;

    public GeneralPage()
    {
        InitializeComponent();
        Theme.SelectedIndex = Settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        StartWithWindows.IsOn = Startup.Enabled;
        TrayIcon.IsOn = Settings.ShowTrayIcon;
        Hotkeys.IsOn = Settings.Hotkeys;
        Mute.IsOn = Settings.MuteAll;
        Scripts.IsOn = Settings.AllowWebScripts;
        Internet.IsOn = Settings.AllowWebInternet;
        loading = false;
    }

    void ThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading) return;
        Settings.Theme = (string)((ComboBoxItem)Theme.SelectedItem).Tag;
        App.MainWindow?.ApplyTheme(Settings.Theme);
        SettingsStore.Changed();
    }

    void StartupToggled(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        try { Startup.Enabled = StartWithWindows.IsOn; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(ex); }
        loading = true;
        StartWithWindows.IsOn = Startup.Enabled; // show what actually happened
        loading = false;
    }

    void Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        Settings.ShowTrayIcon = TrayIcon.IsOn;
        Settings.Hotkeys = Hotkeys.IsOn;
        Settings.MuteAll = Mute.IsOn;
        Settings.AllowWebScripts = Scripts.IsOn;
        Settings.AllowWebInternet = Internet.IsOn;
        SettingsStore.Changed();
    }

    void OpenLogs(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(ErrorLog.Folder);
        Process.Start("explorer.exe", $"\"{ErrorLog.Folder}\"")?.Dispose();
    }
}
