using System.Text.Json;

namespace DynamicWallpaper.Core;

public static class Mpv
{
    public static IReadOnlyList<string> Arguments(string file, string pipeName, int volume, bool startPaused) =>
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
        "--no-border",
        "--no-window-dragging",
        "--auto-window-resize=no",
        "--keepaspect-window=no",
        "--panscan=1.0",               // fill the screen, cropping instead of black bars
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
        $@"--input-ipc-server=\\.\pipe\{pipeName}",
        "--",
        file,
    ];

    public static string SetPause(bool paused) =>
        JsonSerializer.Serialize(new { command = new object[] { "set_property", "pause", paused } }) + "\n";

    public static string Quit() => JsonSerializer.Serialize(new { command = new[] { "quit" } }) + "\n";
}
