using System.Globalization;
using System.Text.Json;

namespace DynamicWallpaper.Core;

public static class Mpv
{
    /// <summary>mpv.exe in the app's "mpv" folder or next to the app, or null if it is not installed.</summary>
    public static string? Find(string appFolder)
    {
        // Only our own folders: launcher-style installs on PATH start mpv as a second process we cannot track.
        string[] candidates = [Path.Combine(appFolder, "mpv", "mpv.exe"), Path.Combine(appFolder, "mpv.exe")];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static IReadOnlyList<string> Arguments(string file, string pipeName, LibraryItem options, int volume, bool startPaused) =>
    [
        $"--title={pipeName}",           // how the app recognises this window
        "--sid=no",
        "--sub-auto=no",
        "--audio-file-auto=no",
        "--load-scripts=no",
        "--ytdl=no",
        volume <= 0 ? "--audio=no" : "--audio=auto",
        "--no-config",
        "--no-terminal",
        "--force-window=yes",
        "--geometry=-9999:0",          // start off screen until it is moved behind the icons
        "--window-minimized=yes",      // otherwise mpv takes the keyboard focus; the app restores the window itself
        "--no-border",
        "--no-window-dragging",
        "--auto-window-resize=no",
        "--keepaspect-window=no",
        // Fill crops to cover the screen, Fit shows everything, Stretch ignores the shape.
        $"--panscan={(options.Fit == FitMode.Fill ? "1.0" : "0.0")}",
        $"--keepaspect={(options.Fit == FitMode.Stretch ? "no" : "yes")}",
        string.Create(CultureInfo.InvariantCulture, $"--speed={options.Speed:0.##}"),
        string.Create(CultureInfo.InvariantCulture, $"--brightness={options.Brightness}"),
        string.Create(CultureInfo.InvariantCulture, $"--contrast={options.Contrast}"),
        string.Create(CultureInfo.InvariantCulture, $"--saturation={options.Saturation}"),
        "--loop-file=inf",
        "--image-display-duration=inf",
        "--hwdec=auto-safe",
        "--no-osc",
        "--osd-level=0",
        "--input-default-bindings=no",
        "--input-vo-keyboard=no",
        "--cursor-autohide=no",
        "--stop-screensaver=no",
        "--media-controls=no",
        $"--volume={Math.Clamp(volume, 0, 100)}",
        $"--pause={(startPaused ? "yes" : "no")}",
        "--mute=yes",                   // the app unmutes once it knows whether this monitor should play sound
        $@"--input-ipc-server=\\.\pipe\{pipeName}",
        "--",
        file,
    ];

    public static string SetPause(bool paused) => SetProperty("pause", paused);

    public static string SetMute(bool muted) => SetProperty("mute", muted);

    static string SetProperty(string name, object value) =>
        JsonSerializer.Serialize(new { command = new[] { "set_property", name, value } }) + "\n";
}
