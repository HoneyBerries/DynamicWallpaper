using System.Text.Json;

namespace DynamicWallpaper.Core;

public sealed class MonitorWallpaper
{
    public string Source { get; set; } = "";
    public int Volume { get; set; }
}

public sealed class AppSettings
{
    /// <summary>Key used for "every monitor that has no wallpaper of its own".</summary>
    public const string AllMonitors = "*";

    public Dictionary<string, MonitorWallpaper> Monitors { get; set; } = new();
    public bool PauseWhenCovered { get; set; } = true;
    public double CoverThreshold { get; set; } = 0.95;
    public bool PauseAllMonitors { get; set; }
    public bool PauseOnBattery { get; set; } = true;
    public bool AllowWebScripts { get; set; }
    public bool AllowWebInternet { get; set; }

    public MonitorWallpaper? For(string monitor)
    {
        if (Monitors.TryGetValue(monitor, out var own) && own.Source.Length > 0) return own;
        return Monitors.TryGetValue(AllMonitors, out var all) && all.Source.Length > 0 ? all : null;
    }

    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new();
            s.Monitors ??= new();
            foreach (var key in s.Monitors.Where(p => p.Value?.Source is null).Select(p => p.Key).ToList())
                s.Monitors.Remove(key);
            s.CoverThreshold = Math.Clamp(s.CoverThreshold, 0.5, 1.0);
            return s;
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
