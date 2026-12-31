using System.Text.Json;
using System.Text.Json.Serialization;

namespace DynamicWallpaper.Core;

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
        if (Same(Night.Source, source)) Night.Source = "";
        foreach (var key in Monitors.Where(p => Same(p.Value, source)).Select(p => p.Key).ToList()) Monitors.Remove(key);
    }

    /// <summary>
    /// Choosing for "all monitors" replaces the per-monitor choices and stops the playlist, and also the
    /// night wallpaper if it is showing, so that the choice is seen. An empty source for one monitor means
    /// that monitor shows nothing.
    /// </summary>
    public void SetWallpaper(string monitor, string source, TimeOnly? time = null)
    {
        if (monitor == AllMonitors)
        {
            Monitors.Clear();
            Playlist.Enabled = false;
            if (Night.IsNow(time ?? TimeOnly.FromDateTime(DateTime.Now))) Night.Enabled = false;
        }
        if (source.Length == 0 && monitor == AllMonitors) Monitors.Remove(monitor);
        else Monitors[monitor] = source;
    }

    /// <summary>
    /// What a monitor should show. A monitor's own choice beats the night wallpaper, which beats the
    /// playlist, which beats "all monitors".
    /// </summary>
    public string? SourceFor(string monitor, string? playlistCurrent = null, bool night = false)
    {
        if (monitor != AllMonitors && Monitors.TryGetValue(monitor, out var own)) return own.Length > 0 ? own : null;
        if (night) return Night.Source;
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
        Playlist.IntervalMinutes = Math.Clamp(Playlist.IntervalMinutes, 1, 24 * 60);
        Pause.Apps.RemoveAll(r => r is null || r.Process is null || AppRules.Clean(r.Process).Length == 0);
        Pause.CoverThreshold = double.IsFinite(Pause.CoverThreshold) ? Math.Clamp(Pause.CoverThreshold, 0.5, 1) : 0.95;
    }

    /// <summary>
    /// Reads the settings. A damaged file is set aside and defaults are used. If the file exists but
    /// cannot be read, the result is <paramref name="fallback"/> so that nothing is lost.
    /// </summary>
    public static AppSettings Load(string path, AppSettings? fallback = null)
    {
        using var gate = new FileGate();
        try
        {
            // A save that was cut short can leave only the copy from before it.
            if (!File.Exists(path)) return File.Exists(path + ".bak") ? Read(path + ".bak") : new();
            return Read(path);
        }
        catch (JsonException)
        {
            // Keep the unreadable file so the user can recover it, then use the copy from before the last save.
            try
            {
                File.Copy(path, path + ".bad", true);
                if (File.Exists(path + ".bak")) return Read(path + ".bak");
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
            return new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return fallback ?? new() { ReadFailed = true };
        }
    }

    static AppSettings Read(string path)
    {
        var text = Retry(() =>
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        });
        var settings = JsonSerializer.Deserialize<AppSettings>(text) ?? new();
        settings.Normalize();
        return settings;
    }

    /// <summary>Writes the first settings file, with the sample wallpapers already in the library.</summary>
    public static void CreateIfMissing(string path, string samplesFolder)
    {
        if (File.Exists(path) || File.Exists(path + ".bak")) return;
        var settings = new AppSettings();
        if (Directory.Exists(samplesFolder))
            foreach (var page in Directory.EnumerateFiles(samplesFolder, "*.html", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
                settings.Add(page);
        settings.Save(path);
    }

    /// <summary>True when the file could not be read; saving would overwrite the user's real settings.</summary>
    [JsonIgnore]
    public bool ReadFailed { get; private set; }

    /// <summary>Reads, changes and saves in one turn, so that nothing the other program saves in between is lost.</summary>
    public static void Update(string path, Action<AppSettings> change, AppSettings? fallback = null)
    {
        using var gate = new FileGate();
        var settings = Load(path, fallback);
        change(settings);
        settings.Save(path);
    }

    /// <summary>Writes the file and returns the time stamped on what was written.</summary>
    public DateTime Save(string path)
    {
        if (ReadFailed) throw new IOException("The settings file could not be read, so it was not overwritten.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var gate = new FileGate();
        var temp = path + ".tmp";
        // On the disk before it replaces the old file, so a power cut cannot leave an empty one.
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, this, new JsonSerializerOptions { WriteIndented = true });
            stream.Flush(flushToDisk: true);
        }
        Retry(() =>
        {
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
            return true;
        });
        return File.GetLastWriteTimeUtc(path);
    }

    // The tray app and the settings program take turns with the file.
    sealed class FileGate : IDisposable
    {
        readonly Mutex? mutex;
        readonly bool held;

        public FileGate()
        {
            try
            {
                mutex = new Mutex(false, "DynamicWallpaper.SettingsFile");
                held = mutex.WaitOne(3000);
            }
            catch (AbandonedMutexException) { held = true; } // the other program died while holding it
            // For example when the other program runs as administrator. Better to go without turns than to fail.
            catch (Exception e) when (e is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException) { }
        }

        public void Dispose()
        {
            if (held) mutex!.ReleaseMutex();
            mutex?.Dispose();
        }
    }

    // Something else, such as a virus scanner, may have the file open for a moment.
    static T Retry<T>(Func<T> action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return action(); }
            catch (Exception e) when (attempt < 5 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(50 * attempt); }
        }
    }
}
