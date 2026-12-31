namespace DynamicWallpaper.Core;

public enum FitMode { Fill, Fit, Stretch }

/// <summary>One wallpaper the user has added, with the options that belong to it.</summary>
public sealed class LibraryItem
{
    public string Source { get; set; } = "";
    public string Name { get; set; } = "";
    public int Volume { get; set; }
    public double Speed { get; set; } = 1;
    public FitMode Fit { get; set; }
    public int Brightness { get; set; }
    public int Contrast { get; set; }
    public int Saturation { get; set; }

    public static string DefaultName(string source) =>
        WallpaperSource.Classify(source) == WallpaperKind.WebUrl && Uri.TryCreate(source, UriKind.Absolute, out var url)
            ? url.Host
            : Path.GetFileNameWithoutExtension(source);

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Name)) Name = DefaultName(Source);
        Volume = Math.Clamp(Volume, 0, 100);
        Speed = double.IsFinite(Speed) ? Math.Clamp(Speed, 0.25, 4) : 1;
        if (!Enum.IsDefined(Fit)) Fit = FitMode.Fill;
        Brightness = Math.Clamp(Brightness, -100, 100);
        Contrast = Math.Clamp(Contrast, -100, 100);
        Saturation = Math.Clamp(Saturation, -100, 100);
    }
}
