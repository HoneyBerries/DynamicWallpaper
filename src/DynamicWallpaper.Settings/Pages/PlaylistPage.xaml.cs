using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DynamicWallpaper.Settings.Pages;

public sealed partial class PlaylistPage : Page
{
    static PlaylistSettings Playlist => SettingsStore.Current.Playlist;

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
