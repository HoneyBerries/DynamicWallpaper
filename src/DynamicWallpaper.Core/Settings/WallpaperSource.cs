namespace DynamicWallpaper.Core;

public enum WallpaperKind { Unknown, Video, WebPage, WebUrl }

public static class WallpaperSource
{
    // What the web player can show, then what needs mpv.
    public static readonly string[] VideoExtensions = [.. MediaPage.Videos, .. MediaPage.Pictures, ".mkv", ".avi", ".wmv"];

    public static readonly string[] PageExtensions = [".html", ".htm"];

    public static IEnumerable<string> AllExtensions => VideoExtensions.Concat(PageExtensions);

    /// <summary>A web page can read its whole folder, so broad folders are refused.</summary>
    public static bool HasOwnFolder(string page)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(page));
        if (folder is null || folder == Path.GetPathRoot(folder)) return false;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var trimmed = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        if (profile.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase)) return false; // a parent of the user folder
        string[] broad =
        [
            profile, Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        ];
        return !broad.Any(b => b.Length > 0 && string.Equals(Path.TrimEndingDirectorySeparator(folder), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Why this source cannot be shown, or null if it can.</summary>
    public static string? Problem(string source, bool mpv)
    {
        var kind = Classify(source);
        if (kind is WallpaperKind.Video or WallpaperKind.WebPage && !File.Exists(source))
            return "File not found: " + source;
        return kind switch
        {
            WallpaperKind.Unknown => "Unsupported file type: " + source,
            WallpaperKind.Video when !mpv && !MediaPage.CanShow(source) =>
                "This type of video needs mpv. Put it in the 'mpv' folder next to DynamicWallpaper.exe (see README).",
            WallpaperKind.WebPage when !HasOwnFolder(source) =>
                "Put the web page in a folder of its own, not directly in a drive, your user folder, Downloads, Desktop or Documents.",
            _ => null,
        };
    }

    public static WallpaperKind Classify(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return WallpaperKind.Unknown;
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https"))
            return WallpaperKind.WebUrl;
        var ext = Path.GetExtension(source).ToLowerInvariant();
        if (PageExtensions.Contains(ext)) return WallpaperKind.WebPage;
        return VideoExtensions.Contains(ext) ? WallpaperKind.Video : WallpaperKind.Unknown;
    }
}
