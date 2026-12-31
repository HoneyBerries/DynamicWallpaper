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
        StartWithWindows.IsOn = ShellIntegration.StartsWithWindows;
        ExplorerMenu.IsOn = ShellIntegration.HasExplorerMenu;
        TrayIcon.IsOn = Settings.ShowTrayIcon;
        Hotkeys.IsOn = Settings.Hotkeys;
        Mute.IsOn = Settings.MuteAll;
        Span.IsOn = Settings.Span;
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

    void StartupToggled(object sender, RoutedEventArgs e) =>
        SetIntegration(StartWithWindows, ShellIntegration.SetStartWithWindows, () => ShellIntegration.StartsWithWindows);

    void ExplorerMenuToggled(object sender, RoutedEventArgs e) =>
        SetIntegration(ExplorerMenu, ShellIntegration.SetExplorerMenu, () => ShellIntegration.HasExplorerMenu);

    void SetIntegration(ToggleSwitch toggle, Action<bool, string> set, Func<bool> actual)
    {
        if (loading) return;
        try { set(toggle.IsOn, SettingsStore.TrayApp); }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Write(e.ToString());
            App.MainWindow?.ShowError("Windows did not allow that change: " + e.Message);
        }
        loading = true;
        toggle.IsOn = actual(); // show what actually happened
        loading = false;
    }

    void Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        Settings.ShowTrayIcon = TrayIcon.IsOn;
        Settings.Hotkeys = Hotkeys.IsOn;
        Settings.MuteAll = Mute.IsOn;
        Settings.Span = Span.IsOn;
        Settings.AllowWebScripts = Scripts.IsOn;
        Settings.AllowWebInternet = Internet.IsOn;
        SettingsStore.Changed();
    }

    void OpenLogs(object sender, RoutedEventArgs e) => Log.OpenFolder();
}
