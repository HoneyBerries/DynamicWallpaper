using System.Text.Json.Serialization;

namespace DynamicWallpaper.Core;

/// <summary>The choice that decides what a monitor shows.</summary>
public enum WallpaperRule { Own, Night, Playlist, AllMonitors }

/// <summary>Everything the user can choose, and the rules for which wallpaper a monitor shows.</summary>
public sealed class AppSettings
{
    /// <summary>Key used for "every monitor that has no wallpaper of its own".</summary>
    public const string AllMonitors = "*";

    /// <summary>The monitor name of the one wallpaper stretched over all monitors. It has no choice of its own.</summary>
    public const string SpanMonitor = "span";

    /// <summary>Monitor name (or <see cref="AllMonitors"/>) to wallpaper source.</summary>
    public Dictionary<string, string> Monitors { get; set; } = new();
    public List<LibraryItem> Library { get; set; } = new();
    public PlaylistSettings Playlist { get; set; } = new();
    public PauseSettings Pause { get; set; } = new();
    public NightSettings Night { get; set; } = new();
    /// <summary>Stretch one wallpaper over all monitors instead of giving each its own.</summary>
    public bool Span { get; set; }
    public bool MuteAll { get; set; }
    public bool ShowTrayIcon { get; set; } = true;
    public bool Hotkeys { get; set; } = true;
    public bool AllowWebScripts { get; set; }
    public bool AllowWebInternet { get; set; }
    /// <summary>"System", "Light" or "Dark".</summary>
    public string Theme { get; set; } = "System";

    /// <summary>True when the file could not be read; saving would overwrite the user's real settings.</summary>
    [JsonIgnore]
    public bool ReadFailed { get; internal set; }

    /// <summary>Whether two sources name the same wallpaper.</summary>
    public static bool SameSource(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public LibraryItem? Find(string source) => Library.FirstOrDefault(i => SameSource(i.Source, source));

    /// <summary>The options for a source; defaults if it is not in the library.</summary>
    public LibraryItem ItemFor(string source) =>
        Find(source) ?? new LibraryItem { Source = source, Name = LibraryItem.DefaultName(source) };

    public LibraryItem Add(string source)
    {
        if (Find(source) is { } existing) return existing;
        var item = new LibraryItem { Source = source, Name = LibraryItem.DefaultName(source) };
        Library.Add(item);
        return item;
    }

    public void Remove(string source)
    {
        Library.RemoveAll(i => SameSource(i.Source, source));
        Playlist.Items.RemoveAll(s => SameSource(s, source));
        if (SameSource(Night.Source, source)) Night.Source = "";
        foreach (var key in Monitors.Where(p => SameSource(p.Value, source)).Select(p => p.Key).ToList()) Monitors.Remove(key);
    }

    /// <summary>
    /// Choosing for "all monitors" replaces the per-monitor choices and stops the playlist, and also the
    /// night wallpaper if it is showing, so that the choice is seen. An empty source for one monitor means
    /// that monitor shows nothing.
    /// </summary>
    public void SetWallpaper(string monitor, string source, TimeOnly? now = null)
    {
        if (monitor == AllMonitors)
        {
            Monitors.Clear();
            Playlist.Enabled = false;
            if (Night.IsNow(now)) Night.Enabled = false;
        }
        if (monitor != AllMonitors || source.Length > 0) Monitors[monitor] = source;
    }

    /// <summary>
    /// Which choice decides what a monitor shows. A monitor's own choice beats the night wallpaper, which
    /// beats the playlist, which beats "all monitors".
    /// </summary>
    public WallpaperRule RuleFor(string monitor, bool night) =>
        monitor != AllMonitors && Monitors.ContainsKey(monitor) ? WallpaperRule.Own
        : night ? WallpaperRule.Night
        : Playlist.Enabled ? WallpaperRule.Playlist
        : WallpaperRule.AllMonitors;

    /// <summary>What a monitor should show, following <see cref="RuleFor"/>.</summary>
    public string? SourceFor(string monitor, string? playlistCurrent = null, bool night = false)
    {
        var rule = RuleFor(monitor, night);
        if (rule == WallpaperRule.Own) return Monitors[monitor] is { Length: > 0 } own ? own : null;
        if (rule == WallpaperRule.Night) return Night.Source;
        // A playlist that has nothing to show leaves the choice for all monitors in place.
        if (rule == WallpaperRule.Playlist && !string.IsNullOrEmpty(playlistCurrent)) return playlistCurrent;
        return Monitors.TryGetValue(AllMonitors, out var all) && all.Length > 0 ? all : null;
    }

    /// <summary>Repairs values a hand-edited or old file may contain.</summary>
    public void Normalize()
    {
        Monitors ??= new();
        Library ??= new();
        Playlist ??= new();
        Pause ??= new();
        Night ??= new();
        Night.Source ??= "";
        Playlist.Items ??= new();
        Pause.Apps ??= new();
        Theme = Theme is "Light" or "Dark" ? Theme : "System";
        foreach (var key in Monitors.Where(p => p.Value is null || (p.Key == AllMonitors && p.Value.Length == 0)).Select(p => p.Key).ToList()) Monitors.Remove(key);
        Library.RemoveAll(i => i is null || string.IsNullOrWhiteSpace(i.Source));
        foreach (var item in Library) item.Normalize();
        Playlist.Items.RemoveAll(string.IsNullOrWhiteSpace);
        Playlist.Items = Playlist.Items.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Playlist.IntervalMinutes = Math.Clamp(Playlist.IntervalMinutes, PlaylistSettings.MinInterval, PlaylistSettings.MaxInterval);
        Pause.Apps.RemoveAll(r => r is null || r.Process is null || AppRules.Clean(r.Process).Length == 0);
        Pause.CoverThreshold = double.IsFinite(Pause.CoverThreshold) ? Math.Clamp(Pause.CoverThreshold, 0.5, 1) : 0.95;
    }
}
