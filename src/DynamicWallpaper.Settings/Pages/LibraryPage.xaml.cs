using System.Collections.ObjectModel;
using DynamicWallpaper.Core;
using DynamicWallpaper.Settings.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
        // A stretched wallpaper is the same on every monitor, so there is nothing to choose between.
        foreach (var m in Settings.Span ? [] : Native.Monitors())
            Monitors.Items.Add(new Target(m.Device,
                $"Monitor {n++} ({m.Monitor.Right - m.Monitor.Left}x{m.Monitor.Bottom - m.Monitor.Top}{((m.Flags & 1) != 0 ? ", main" : "")})"));
        Monitors.SelectedIndex = 0;

        foreach (var item in Settings.Library) AddCard(item);
        Gallery.ItemsSource = cards;
        ShowEmptyHint();
        loading = false;

        if (cards.Count > 0 && Environment.GetCommandLineArgs().Contains("--select")) Loaded += (_, _) => Gallery.SelectedIndex = 0;
    }

    /// <summary>True while a file picker or dialog of this page is open.</summary>
    public bool Choosing { get; private set; }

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
        if (last is null)
        {
            App.MainWindow?.ShowError("Nothing there can be used as a wallpaper. Pick a video, picture, web page or web address.");
            return;
        }
        ShowEmptyHint();
        Gallery.SelectedItem = last;
        SettingsStore.Changed();
    }

    // Reports a failure in the window instead of only in the log. A null result means the user cancelled.
    async void AddFrom(Func<Task<IReadOnlyList<string>?>> choose)
    {
        Choosing = true;
        try
        {
            if (await choose() is { } sources) Add(sources);
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            App.MainWindow?.ShowError("Could not add from there: " + e.Message);
        }
        finally { Choosing = false; }
    }

    void AddFiles(object sender, RoutedEventArgs e) => AddFrom(Pickers.WallpaperFiles);

    void AddFolder(object sender, RoutedEventArgs e) => AddFrom(Pickers.WallpaperFolder);

    async void AddWebsite(object sender, RoutedEventArgs e)
    {
        var address = new TextBox { PlaceholderText = "https://" };
        AutomationProperties.SetName(address, "Web address");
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
        Choosing = true;
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        }
        finally { Choosing = false; }
        var text = address.Text.Trim();
        if (text.Length == 0) return;
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out _)) text = ""; // reported by Add
        Add(new List<string> { text });
    }

    void DragOverGallery(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Link;
    }

    void DropOnGallery(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var data = e.DataView;
        AddFrom(async () => (await data.GetStorageItemsAsync())
            .SelectMany(i => Directory.Exists(i.Path) ? Pickers.InFolder(i.Path) : new[] { i.Path })
            .ToList());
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
        bool mpv = HasMpv;
        MpvHint.Visibility = mpv ? Visibility.Collapsed : Visibility.Visible;
        Speed.IsEnabled = mpv;
        Volume.Header = video ? "Volume" : "Volume (web pages are just on or off)";
        ShowOptions(card.Item);
        ShowStatus();
        loading = false;
    }

    static bool HasMpv => Mpv.Find(Path.GetDirectoryName(SettingsStore.TrayApp)!) is not null;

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
        Status.Text = Settings.RuleFor(Monitor, Settings.Night.IsNow()) switch
        {
            WallpaperRule.Night => "It is night, so the night wallpaper is showing.",
            WallpaperRule.Playlist => "A playlist is running.",
            _ => Settings.SourceFor(Monitor) is { } current && AppSettings.SameSource(current, card.Item.Source)
                ? "This is the wallpaper here now." : "",
        };
    }

    void NameChanged(object sender, TextChangedEventArgs e)
    {
        // Raised late, also for text set by code, so only a real change counts.
        if (loading || Selected is not { } card || ItemName.Text.Trim().Length == 0 || ItemName.Text.Trim() == card.Item.Name) return;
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
        // Checked before saving, so that a mistake does not replace the wallpaper in use.
        if (WallpaperSource.Problem(card.Item.Source, HasMpv) is { } problem)
        {
            App.MainWindow?.ShowError(problem);
            return;
        }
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
