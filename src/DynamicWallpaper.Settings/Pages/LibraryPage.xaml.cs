using System.Collections.ObjectModel;
using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.ApplicationModel.DataTransfer;

namespace DynamicWallpaper.Settings.Pages;

public sealed partial class LibraryPage : Page
{
    sealed record Target(string Key, string Label) { public override string ToString() => Label; }

    static AppSettings Settings => SettingsStore.Current;

    readonly ObservableCollection<WallpaperCard> cards = new();
    bool loading = true;

    public LibraryPage()
    {
        InitializeComponent();

        Monitors.Items.Add(new Target(AppSettings.AllMonitors, "All monitors"));
        int n = 1;
        foreach (var m in Native.Monitors())
            Monitors.Items.Add(new Target(m.Device,
                $"Monitor {n++} ({m.Monitor.Right - m.Monitor.Left}x{m.Monitor.Bottom - m.Monitor.Top}{((m.Flags & 1) != 0 ? ", main" : "")})"));
        Monitors.SelectedIndex = 0;

        foreach (var item in Settings.Library) AddCard(item);
        Gallery.ItemsSource = cards;
        ShowEmptyHint();
        loading = false;

        if (cards.Count > 0 && Environment.GetCommandLineArgs().Contains("--select")) Loaded += (_, _) => Gallery.SelectedIndex = 0;
    }

    string Monitor => ((Target)Monitors.SelectedItem).Key;
    WallpaperCard? Selected => Gallery.SelectedItem as WallpaperCard;

    WallpaperCard AddCard(LibraryItem item)
    {
        var card = new WallpaperCard(item);
        cards.Add(card);
        _ = card.LoadThumbnail();
        return card;
    }

    void ShowEmptyHint() => Empty.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    void Add(IEnumerable<string> sources)
    {
        WallpaperCard? last = null;
        foreach (var source in sources)
        {
            if (WallpaperSource.Classify(source) == WallpaperKind.Unknown) continue;
            bool known = Settings.Find(source) is not null;
            var item = Settings.Add(source);
            last = known ? cards.FirstOrDefault(c => c.Item == item) : AddCard(item);
        }
        if (last is null) return;
        ShowEmptyHint();
        Gallery.SelectedItem = last;
        SettingsStore.Changed();
    }

    async void AddFiles(object sender, RoutedEventArgs e) => Add(await Pickers.WallpaperFiles());

    async void AddFolder(object sender, RoutedEventArgs e) => Add(await Pickers.WallpaperFolder());

    async void AddWebsite(object sender, RoutedEventArgs e)
    {
        var address = new TextBox { PlaceholderText = "https://" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme, // dialogs do not inherit the window's theme by themselves
            Title = "Add a website",
            Content = address,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var text = address.Text.Trim();
        if (text.Length == 0) return;
        if (!text.Contains("://")) text = "https://" + text;
        Add([text]);
    }

    void DragOverGallery(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Link;
    }

    async void DropOnGallery(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var items = await e.DataView.GetStorageItemsAsync();
        Add(items.Select(i => i.Path));
    }

    void MonitorChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!loading) ShowStatus();
    }

    void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Selected is not { } card)
        {
            Details.Visibility = Visibility.Collapsed;
            return;
        }
        loading = true;
        Details.Visibility = Visibility.Visible;
        ItemName.Text = card.Item.Name;
        bool video = WallpaperSource.Classify(card.Item.Source) == WallpaperKind.Video;
        VideoOptions.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
        bool mpv = Mpv.Find(Path.GetDirectoryName(SettingsStore.TrayApp)!) is not null;
        MpvHint.Visibility = mpv ? Visibility.Collapsed : Visibility.Visible;
        Speed.IsEnabled = mpv;
        Volume.Header = video ? "Volume" : "Volume (web pages are just on or off)";
        ShowOptions(card.Item);
        ShowStatus();
        loading = false;
    }

    void ShowOptions(LibraryItem item)
    {
        Volume.Value = item.Volume;
        Speed.Value = item.Speed * 100;
        Fit.SelectedIndex = (int)item.Fit;
        Brightness.Value = item.Brightness;
        Contrast.Value = item.Contrast;
        Saturation.Value = item.Saturation;
    }

    void ShowStatus()
    {
        if (Selected is not { } card) return;
        Status.Text = Settings.Monitors.TryGetValue(Monitor, out var current) && current == card.Item.Source
            ? "This is the wallpaper here now."
            : Settings.Playlist.Enabled ? "A playlist is running." : "";
    }

    void NameChanged(object sender, TextChangedEventArgs e)
    {
        if (loading || Selected is not { } card || ItemName.Text.Trim().Length == 0) return;
        card.Item.Name = ItemName.Text.Trim();
        card.Renamed();
        SettingsStore.Changed();
    }

    void OptionSlid(object sender, RangeBaseValueChangedEventArgs e) => StoreOptions();

    void FitChanged(object sender, SelectionChangedEventArgs e) => StoreOptions();

    void StoreOptions()
    {
        if (loading || Selected is not { } card) return;
        var item = card.Item;
        item.Volume = (int)Volume.Value;
        item.Speed = Speed.Value / 100;
        item.Fit = (FitMode)Math.Max(0, Fit.SelectedIndex);
        item.Brightness = (int)Brightness.Value;
        item.Contrast = (int)Contrast.Value;
        item.Saturation = (int)Saturation.Value;
        SettingsStore.Changed();
    }

    void ResetOptions(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } card) return;
        loading = true;
        ShowOptions(new LibraryItem { Volume = card.Item.Volume });
        loading = false;
        StoreOptions();
    }

    void SetAsWallpaper(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } card) return;
        Settings.SetWallpaper(Monitor, card.Item.Source);
        SettingsStore.Flush();
        ShowStatus();
    }

    void ClearMonitor(object sender, RoutedEventArgs e)
    {
        Settings.SetWallpaper(Monitor, "");
        SettingsStore.Flush();
        ShowStatus();
    }

    void RemoveItem(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } card) return;
        Settings.Remove(card.Item.Source);
        cards.Remove(card);
        ShowEmptyHint();
        SettingsStore.Flush();
    }
}
