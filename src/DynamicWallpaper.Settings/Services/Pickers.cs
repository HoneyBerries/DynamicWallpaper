using DynamicWallpaper.Core;
using Windows.Storage.Pickers;

namespace DynamicWallpaper.Settings.Services;

internal static class Pickers
{
    /// <summary>The handle pickers need in a desktop app. Set by the main window.</summary>
    public static IntPtr Window { get; set; }

    public static async Task<IReadOnlyList<string>?> WallpaperFiles()
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Window);
        foreach (var extension in WallpaperSource.VideoExtensions) picker.FileTypeFilter.Add(extension);
        picker.FileTypeFilter.Add(".html");
        picker.FileTypeFilter.Add(".htm");
        var files = await picker.PickMultipleFilesAsync();
        return files.Count == 0 ? null : files.Select(f => f.Path).ToList();
    }

    /// <summary>Every video and picture directly inside a folder the user chooses.</summary>
    public static async Task<IReadOnlyList<string>?> WallpaperFolder()
    {
        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Window);
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        return folder is null ? null : InFolder(folder.Path);
    }

    public static IReadOnlyList<string> InFolder(string folder) =>
        Directory.EnumerateFiles(folder)
            .Where(f => WallpaperSource.Classify(f) == WallpaperKind.Video)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
