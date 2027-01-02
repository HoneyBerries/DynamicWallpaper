namespace DynamicWallpaper.App.Engine;

/// <summary>Makes the player for a wallpaper, with the options it was given in the library.</summary>
internal static class PlayerFactory
{
    static string? MpvPath => Mpv.Find(AppContext.BaseDirectory);

    public static PlayerSpec SpecFor(string source, string monitor, RectI bounds, AppSettings settings)
    {
        var item = settings.ItemFor(source);
        return new PlayerSpec(monitor, source, bounds, item.Volume, item.Speed, item.Fit, item.Brightness, item.Contrast, item.Saturation);
    }

    /// <summary>Why this source cannot be shown, or null if it can.</summary>
    public static string? Problem(string source) => WallpaperSource.Problem(source, MpvPath is not null);

    /// <summary>Returns a player for the spec, or an explanation of why there cannot be one.</summary>
    public static (Player? Player, string? Problem) Create(PlayerSpec spec) =>
        Problem(spec.Source) is { } problem
            ? (null, problem)
            : (new MpvPlayer(MpvPath!, spec.Source, spec.Options, spec.Volume), null);
}
