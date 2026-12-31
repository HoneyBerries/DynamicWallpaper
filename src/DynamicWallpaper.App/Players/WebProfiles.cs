namespace DynamicWallpaper.App.Players;

/// <summary>The browser profile folders of the web players.</summary>
internal static class WebProfiles
{
    static readonly HashSet<string> InUse = new(StringComparer.OrdinalIgnoreCase);
    static string Folder => Path.Combine(AppPaths.DataFolder, "WebView2");

    // A page keeps its cookies and storage as long as it keeps its profile, so the name follows the page.
    // Two live players must not share one: they would share a browser process, and closing one would take
    // down the other, which happens while the old and new wallpaper of a monitor overlap.
    public static string Take(string monitor, string source, bool media)
    {
        var name = new string(monitor.Where(char.IsLetterOrDigit).ToArray()) + "-" + (media ? "media" : AppPaths.Key(source));
        var candidate = name;
        for (int n = 2; !InUse.Add(candidate); n++) candidate = name + "-" + n;
        return candidate;
    }

    public static void Release(string name) => InUse.Remove(name);

    /// <summary>Deletes the profiles of web wallpapers that left the library. Call before any player starts.</summary>
    public static void Prune(AppSettings settings)
    {
        if (settings.Library.Count == 0 || !Directory.Exists(Folder)) return; // never clear out on doubtful settings
        var keep = settings.Library.Select(i => "-" + AppPaths.Key(i.Source)).Append("-media").ToList();
        foreach (var profile in Directory.GetDirectories(Folder))
        {
            if (keep.Any(Path.GetFileName(profile).Contains)) continue;
            try { Directory.Delete(profile, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("Could not delete an old profile: " + e.Message); }
        }
    }
}
