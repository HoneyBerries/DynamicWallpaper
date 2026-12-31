namespace DynamicWallpaper.Core;

public enum WallpaperKind { Unknown, Video, WebPage, WebUrl }

public static class WallpaperSource
{
    public static readonly string[] VideoExtensions =
        [".mp4", ".mkv", ".webm", ".mov", ".avi", ".wmv", ".m4v", ".gif", ".png", ".jpg", ".jpeg", ".bmp", ".webp"];

    public static readonly string[] PageExtensions = [".html", ".htm"];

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
