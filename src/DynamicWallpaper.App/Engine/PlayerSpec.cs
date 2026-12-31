namespace DynamicWallpaper.App.Engine;

/// <summary>
/// Everything that decides how one monitor's player is started. A running player is kept
/// when its spec has not changed, so saving an unrelated setting does not restart it.
/// </summary>
internal sealed record PlayerSpec(
    string Monitor, string Source, RectI Bounds, int Volume,
    double Speed, FitMode Fit, int Brightness, int Contrast, int Saturation,
    bool Scripts, bool Internet)
{
    public LibraryItem Options => new()
    {
        Source = Source, Speed = Speed, Fit = Fit,
        Brightness = Brightness, Contrast = Contrast, Saturation = Saturation,
    };
}
