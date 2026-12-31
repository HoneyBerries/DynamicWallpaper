using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace DynamicWallpaper.Settings.Pages;

public sealed partial class PerformancePage : Page
{
    static PauseSettings Pause => SettingsStore.Current.Pause;

    readonly bool loading = true;

    public PerformancePage()
    {
        InitializeComponent();
        Covered.IsOn = Pause.WhenCovered;
        Threshold.Value = Math.Round(Pause.CoverThreshold * 100);
        AllMonitors.IsOn = Pause.AllMonitors;
        FullScreen.IsOn = Pause.OnFullScreen;
        Battery.IsOn = Pause.OnBattery;
        Saver.IsOn = Pause.OnBatterySaver;
        Remote.IsOn = Pause.OnRemoteDesktop;
        Stop.IsOn = Pause.StopInsteadOfPause;
        ShowRules();
        loading = false;
    }

    void Changed(object sender, RoutedEventArgs e) => Store();

    void Slid(object sender, RangeBaseValueChangedEventArgs e) => Store();

    void Store()
    {
        if (loading) return;
        Pause.WhenCovered = Covered.IsOn;
        Pause.CoverThreshold = Threshold.Value / 100;
        Pause.AllMonitors = AllMonitors.IsOn;
        Pause.OnFullScreen = FullScreen.IsOn;
        Pause.OnBattery = Battery.IsOn;
        Pause.OnBatterySaver = Saver.IsOn;
        Pause.OnRemoteDesktop = Remote.IsOn;
        Pause.StopInsteadOfPause = Stop.IsOn;
        SettingsStore.Changed();
    }

    void SuggestOnTyping(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) Suggest();
    }

    void SuggestOnFocus(object sender, RoutedEventArgs e) => Suggest();

    // Programs with a window of their own, which is what a game or editor is.
    void Suggest()
    {
        var typed = ProgramName.Text.Trim();
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
                if (process.MainWindowHandle != IntPtr.Zero && process.ProcessName != "DynamicWallpaper.Settings"
                    && process.ProcessName.Contains(typed, StringComparison.OrdinalIgnoreCase))
                    names.Add(process.ProcessName);
        }
        ProgramName.ItemsSource = names.ToList();
    }

    void AddRule(object sender, RoutedEventArgs e)
    {
        var name = AppRules.Clean(ProgramName.Text);
        if (name.Length == 0) return;
        Pause.Apps.RemoveAll(r => string.Equals(r.Process, name, StringComparison.OrdinalIgnoreCase));
        Pause.Apps.Add(new AppRule { Process = name, OnlyWhenFocused = Focused.IsChecked == true });
        ProgramName.Text = "";
        ShowRules();
        SettingsStore.Changed();
    }

    void ShowRules()
    {
        Rules.Children.Clear();
        foreach (var rule in Pause.Apps)
        {
            var remove = new Button { Content = "Remove" };
            remove.Click += (_, _) =>
            {
                Pause.Apps.Remove(rule);
                ShowRules();
                SettingsStore.Changed();
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(remove);
            row.Children.Add(new TextBlock
            {
                Text = rule.Process + (rule.OnlyWhenFocused ? " (while active)" : " (while running)"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            Rules.Children.Add(row);
        }
    }
}
