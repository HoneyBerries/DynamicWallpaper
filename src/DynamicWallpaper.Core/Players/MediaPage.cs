using System.Globalization;

namespace DynamicWallpaper.Core;

/// <summary>
/// The page that plays videos and pictures when mpv is not installed. It is plain HTML and CSS,
/// which is enough to loop, size and adjust the picture, but not to change speed or volume level.
/// </summary>
public static class MediaPage
{
    internal static readonly string[] Videos = [".mp4", ".m4v", ".webm", ".mov"];
    internal static readonly string[] Pictures = [".gif", ".png", ".jpg", ".jpeg", ".bmp", ".webp"];

    public static bool CanShow(string file)
    {
        var extension = Path.GetExtension(file).ToLowerInvariant();
        return Videos.Contains(extension) || Pictures.Contains(extension);
    }

    public static string Build(string file, LibraryItem options, bool silent)
    {
        var fit = options.Fit switch { FitMode.Fit => "contain", FitMode.Stretch => "fill", _ => "cover" };
        var filter = string.Create(CultureInfo.InvariantCulture,
            $"brightness({1 + options.Brightness / 100.0}) contrast({1 + options.Contrast / 100.0}) saturate({1 + options.Saturation / 100.0})");
        // Leave the filter off when nothing is changed, so video can stay on the graphics card's fast path.
        if (options is { Brightness: 0, Contrast: 0, Saturation: 0 }) filter = "none";
        var url = FileUrl(file);
        var element = Pictures.Contains(Path.GetExtension(file).ToLowerInvariant())
            ? $"""<img src="{url}" alt="">"""
            : $"""<video src="{url}" autoplay loop playsinline disablepictureinpicture{(silent ? " muted" : "")}></video>""";
        return $$"""
            <!doctype html>
            <meta charset="utf-8">
            <title>Dynamic Wallpaper</title>
            <style>
            html, body { margin: 0; width: 100%; height: 100%; overflow: hidden; background: #000; }
            img, video { width: 100%; height: 100%; object-fit: {{fit}}; filter: {{filter}}; }
            </style>
            {{element}}
            """;
    }

    /// <summary>Escapes every part, so that # ? % and quotes in file names are not read as URL or HTML syntax.</summary>
    public static string FileUrl(string path)
    {
        var parts = path.Replace('\\', '/').Split('/')
            .Select((part, i) => i == 0 && part.EndsWith(':') ? part : Uri.EscapeDataString(part));
        var joined = string.Join('/', parts);
        // Network paths (\\server\share) keep the server as the host.
        return joined.StartsWith("//") ? "file:" + joined : "file:///" + joined.TrimStart('/');
    }
}
