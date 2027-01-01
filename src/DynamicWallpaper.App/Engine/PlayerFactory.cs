namespace DynamicWallpaper.App.Engine;

/// <summary>Decides which player shows a wallpaper, and with which options.</summary>
internal static class PlayerFactory
{
    static string? MpvPath => Mpv.Find(AppContext.BaseDirectory);

    /// <summary>
    /// The spec for a wallpaper, holding only the options that affect its kind, so that others do not restart it.
    /// </summary>
    public static PlayerSpec SpecFor(string source, string monitor, RectI bounds, AppSettings settings)
    {
        var item = settings.ItemFor(source);
        int onOrOff = item.Volume > 0 ? 100 : 0;
        if (WallpaperSource.Classify(source) != WallpaperKind.Video)
            return new PlayerSpec(monitor, source, bounds, onOrOff, 1, FitMode.Fill, 0, 0, 0, settings.AllowWebScripts, settings.AllowWebInternet);
        // Without mpv, sound is only on or off and the speed is fixed.
        bool mpv = MpvPath is not null;
        return new PlayerSpec(monitor, source, bounds, mpv ? item.Volume : onOrOff, mpv ? item.Speed : 1,
            item.Fit, item.Brightness, item.Contrast, item.Saturation, false, false);
    }

    /// <summary>Why this source cannot be shown, or null if it can.</summary>
    public static string? Problem(string source) => WallpaperSource.Problem(source, MpvPath is not null);

    /// <summary>Returns a player for the spec, or an explanation of why there cannot be one.</summary>
    public static (Player? Player, string? Problem) Create(PlayerSpec spec)
    {
        if (Problem(spec.Source) is { } problem) return (null, problem);

        bool video = WallpaperSource.Classify(spec.Source) == WallpaperKind.Video;
        if (video && MpvPath is { } mpv)
            return (new MpvPlayer(mpv, spec.Source, spec.Options, spec.Volume), null);
        // Without mpv the web player shows the common video and picture formats itself.
        return (new WebPlayer(spec.Source, spec.Monitor, spec.Volume <= 0, spec.Scripts, spec.Internet, video ? spec.Options : null), null);
    }
}
