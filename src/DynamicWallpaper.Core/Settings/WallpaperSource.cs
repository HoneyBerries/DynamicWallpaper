namespace DynamicWallpaper.Core;

/// <summary>Which files can be a wallpaper.</summary>
public static class WallpaperSource
{
    public static readonly string[] Extensions =
    [
        ".mp4", ".m4v", ".webm", ".mov", ".mkv", ".avi", ".wmv",
        ".gif", ".png", ".jpg", ".jpeg", ".bmp", ".webp",
    ];

    public static bool IsSupported(string source) =>
        Extensions.Contains(Path.GetExtension(source), StringComparer.OrdinalIgnoreCase);

    /// <summary>Why this file cannot be shown, or null if it can.</summary>
    public static string? Problem(string source, bool hasMpv) =>
        !IsSupported(source) ? "Unsupported file type: " + source
        : !File.Exists(source) ? "File not found: " + source
        : !hasMpv ? "The video player, mpv, is missing from the 'mpv' folder next to DynamicWallpaper.exe. Unzip the download again."
        : null;
}
