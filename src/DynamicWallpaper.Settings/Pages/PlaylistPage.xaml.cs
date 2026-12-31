using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DynamicWallpaper.Settings.Pages;

public sealed partial class PlaylistPage : Page
{
    static PlaylistSettings Playlist => SettingsStore.Current.Playlist;
    static NightSettings Night => SettingsStore.Current.Night;

    readonly bool loading = true;

    public PlaylistPage()
    {
        InitializeComponent();
        Enabled.IsOn = Playlist.Enabled;
        Interval.Value = Playlist.IntervalMinutes;
        Shuffle.IsOn = Playlist.Shuffle;

        foreach (var item in SettingsStore.Current.Library)
        {
            var box = new CheckBox
            {
                Content = item.Name,
                Tag = item.Source,
                IsChecked = Playlist.Items.Contains(item.Source, StringComparer.OrdinalIgnoreCase),
            };
            box.Click += ItemClicked;
            Items.Children.Add(box);
        }
        if (Items.Children.Count == 0) Items.Children.Add(new TextBlock { Text = "Add wallpapers in the Library first." });

        NightEnabled.IsOn = Night.Enabled;
        foreach (var item in SettingsStore.Current.Library)
        {
            var choice = new ComboBoxItem { Content = item.Name, Tag = item.Source };
            NightWallpaper.Items.Add(choice);
            if (string.Equals(item.Source, Night.Source, StringComparison.OrdinalIgnoreCase)) NightWallpaper.SelectedItem = choice;
        }
        NightFrom.Time = Night.From.ToTimeSpan();
        NightUntil.Time = Night.Until.ToTimeSpan();
        loading = false;
    }

    void Changed(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        Playlist.Enabled = Enabled.IsOn;
        Playlist.Shuffle = Shuffle.IsOn;
        SettingsStore.Changed();
    }

    void IntervalChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (loading || double.IsNaN(args.NewValue)) return;
        Playlist.IntervalMinutes = (int)Math.Clamp(args.NewValue, 1, 1440);
        SettingsStore.Changed();
    }

    void NightChanged(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        Night.Enabled = NightEnabled.IsOn;
        Night.Source = (NightWallpaper.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        SettingsStore.Changed();
    }

    void NightTimeChanged(object? sender, TimePickerValueChangedEventArgs e)
    {
        if (loading) return;
        Night.From = TimeOnly.FromTimeSpan(NightFrom.Time);
        Night.Until = TimeOnly.FromTimeSpan(NightUntil.Time);
        SettingsStore.Changed();
    }

    public void CommitTyping()
    {
        if (double.TryParse(Interval.Text, out var typed)) Interval.Value = Math.Clamp(typed, 1, 1440);
    }

    void ItemClicked(object sender, RoutedEventArgs e)
    {
        var box = (CheckBox)sender;
        var source = (string)box.Tag;
        Playlist.Items.RemoveAll(s => string.Equals(s, source, StringComparison.OrdinalIgnoreCase));
        if (box.IsChecked == true) Playlist.Items.Add(source);
        SettingsStore.Changed();
    }
}
