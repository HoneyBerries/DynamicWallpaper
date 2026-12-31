namespace DynamicWallpaper.App.Engine;

internal static class PlayerFactory
{
    /// <summary>Returns a player for the spec, or an explanation of why there cannot be one.</summary>
    public static (Player? Player, string? Problem) Create(PlayerSpec spec)
    {
        var kind = WallpaperSource.Classify(spec.Source);
        if (kind is WallpaperKind.Video or WallpaperKind.WebPage && !File.Exists(spec.Source))
            return (null, "File not found: " + spec.Source);

        switch (kind)
        {
            case WallpaperKind.Video:
                if (Mpv.Find(AppContext.BaseDirectory) is { } mpv)
                    return (new MpvPlayer(mpv, spec.Source, spec.Options, spec.Volume), null);
                // Without mpv the web player shows the common formats itself.
                return MediaPage.CanShow(spec.Source)
                    ? (new WebPlayer(spec.Source, spec.Monitor, spec.Volume <= 0, scripts: false, internet: false, media: spec.Options), null)
                    : (null, "This type of video needs mpv. Put it in the 'mpv' folder next to DynamicWallpaper.exe (see README).");
            case WallpaperKind.WebPage when !WallpaperSource.HasOwnFolder(spec.Source):
                return (null, "Put the web page in a folder of its own, not directly in a drive, your user folder, Downloads, Desktop or Documents.");
            case WallpaperKind.WebPage or WallpaperKind.WebUrl:
                return (new WebPlayer(spec.Source, spec.Monitor, spec.Volume <= 0, spec.Scripts, spec.Internet), null);
            default:
                return (null, "Unsupported file type: " + spec.Source);
        }
    }
}
