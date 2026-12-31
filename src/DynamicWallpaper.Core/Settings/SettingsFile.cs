using System.Text.Json;

namespace DynamicWallpaper.Core;

/// <summary>Reads and writes the settings file, which the tray app and the settings program share.</summary>
public static class SettingsFile
{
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
        Save(settings, path);
    }

    /// <summary>Reads, changes and saves in one turn, so that nothing the other program saves in between is lost.</summary>
    public static void Update(string path, Action<AppSettings> change, AppSettings? fallback = null)
    {
        using var gate = new FileGate();
        var settings = Load(path, fallback);
        change(settings);
        Save(settings, path);
    }

    /// <summary>Writes the file and returns the time stamped on what was written.</summary>
    public static DateTime Save(AppSettings settings, string path)
    {
        if (settings.ReadFailed) throw new IOException("The settings file could not be read, so it was not overwritten.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var gate = new FileGate();
        var temp = path + ".tmp";
        // On the disk before it replaces the old file, so a power cut cannot leave an empty one.
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, settings, new JsonSerializerOptions { WriteIndented = true });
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
