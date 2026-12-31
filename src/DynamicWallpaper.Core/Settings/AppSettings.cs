using System.Text.Json;

namespace DynamicWallpaper.Core;

public sealed class AppSettings
{
    /// <summary>Key used for "every monitor that has no wallpaper of its own".</summary>
    public const string AllMonitors = "*";

    /// <summary>Monitor name (or <see cref="AllMonitors"/>) to wallpaper source.</summary>
    public Dictionary<string, string> Monitors { get; set; } = new();
    public List<LibraryItem> Library { get; set; } = new();
    public PlaylistSettings Playlist { get; set; } = new();
    public PauseSettings Pause { get; set; } = new();
    public bool MuteAll { get; set; }
    public bool ShowTrayIcon { get; set; } = true;
    public bool Hotkeys { get; set; } = true;
    public bool AllowWebScripts { get; set; }
    public bool AllowWebInternet { get; set; }
    /// <summary>"System", "Light" or "Dark".</summary>
    public string Theme { get; set; } = "System";

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public LibraryItem? Find(string source) => Library.FirstOrDefault(i => Same(i.Source, source));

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
        Library.RemoveAll(i => Same(i.Source, source));
        Playlist.Items.RemoveAll(s => Same(s, source));
        foreach (var key in Monitors.Where(p => Same(p.Value, source)).Select(p => p.Key).ToList()) Monitors.Remove(key);
    }

    /// <summary>Choosing for "all monitors" replaces the per-monitor choices and stops the playlist.</summary>
    public void SetWallpaper(string monitor, string source)
    {
        if (monitor == AllMonitors)
        {
            Monitors.Clear();
            Playlist.Enabled = false;
        }
        if (source.Length == 0) Monitors.Remove(monitor);
        else Monitors[monitor] = source;
    }

    /// <summary>What a monitor should show. A monitor's own choice beats the playlist, which beats "all monitors".</summary>
    public string? SourceFor(string monitor, string? playlistCurrent = null)
    {
        if (Monitors.TryGetValue(monitor, out var own) && own.Length > 0) return own;
        if (Playlist.Enabled && !string.IsNullOrEmpty(playlistCurrent)) return playlistCurrent;
        return Monitors.TryGetValue(AllMonitors, out var all) && all.Length > 0 ? all : null;
    }

    /// <summary>Repairs values a hand-edited or old file may contain.</summary>
    public void Normalize()
    {
        Monitors ??= new();
        Library ??= new();
        Playlist ??= new();
        Pause ??= new();
        Playlist.Items ??= new();
        Pause.Apps ??= new();
        Theme = Theme is "Light" or "Dark" ? Theme : "System";
        foreach (var key in Monitors.Where(p => string.IsNullOrEmpty(p.Value)).Select(p => p.Key).ToList()) Monitors.Remove(key);
        Library.RemoveAll(i => i is null || string.IsNullOrWhiteSpace(i.Source));
        foreach (var item in Library) item.Normalize();
        Playlist.Items.RemoveAll(string.IsNullOrWhiteSpace);
        Playlist.IntervalMinutes = Math.Clamp(Playlist.IntervalMinutes, 1, 24 * 60);
        Pause.Apps.RemoveAll(r => r is null || string.IsNullOrWhiteSpace(r.Process));
        Pause.CoverThreshold = double.IsFinite(Pause.CoverThreshold) ? Math.Clamp(Pause.CoverThreshold, 0.5, 1) : 0.95;
    }

    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new();
            settings.Normalize();
            return settings;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // Keep the unreadable file so the user can recover it, then start fresh.
            try { File.Copy(path, path + ".bad", true); } catch (IOException) { }
            return new();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }
}
