using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace DynamicWallpaper.App.Players;

/// <summary>Plays video, GIFs and pictures with mpv in its own process.</summary>
internal sealed class MpvPlayer(string mpvPath, string file, LibraryItem options, int volume) : Player
{
    readonly string pipe = "dynamicwallpaper-mpv-" + Guid.NewGuid().ToString("N");
    Task commands = Task.CompletedTask;

    public static string? FindMpv()
    {
        // Only our own folders: launcher-style installs on PATH start mpv as a second process we cannot track.
        var folders = new[] { Path.Combine(AppContext.BaseDirectory, "mpv"), AppContext.BaseDirectory };
        return folders.Select(f => Path.Combine(f, "mpv.exe")).FirstOrDefault(File.Exists);
    }

    public override async Task<bool> StartAsync(bool paused)
    {
        var info = new ProcessStartInfo(mpvPath) { UseShellExecute = false };
        foreach (var arg in Mpv.Arguments(file, pipe, options, volume, paused)) info.ArgumentList.Add(arg);
        var started = Launch(info);
        if (started is null) return false;

        for (int i = 0; i < 200 && !Disposed && !started.HasExited; i++)
        {
            Window = FindWindowTitled(pipe);
            if (Window != IntPtr.Zero)
            {
                await Task.Delay(300); // let mpv finish placing its window before we move it
                return !Disposed;
            }
            await Task.Delay(50);
        }
        if (!Disposed)
            Log.Write($"mpv showed no window for {file}" + (started.HasExited ? $" (exit code {started.ExitCode})" : ""));
        return false;
    }

    // The title is unique to this player.
    static IntPtr FindWindowTitled(string title)
    {
        var found = IntPtr.Zero;
        Native.EnumWindows((hwnd, _) =>
        {
            if (Native.IsWindowVisible(hwnd) && Native.ClassName(hwnd) == "mpv" && Native.Title(hwnd) == title) found = hwnd;
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    public override void SetPaused(bool paused) => Send(Mpv.SetPause(paused));

    public override void SetMuted(bool muted) => Send(Mpv.SetMute(muted));

    // Commands run one after another so that pause and resume cannot overtake each other.
    void Send(string command) => commands = commands.ContinueWith(_ =>
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipe, PipeDirection.InOut);
            client.Connect(2000);
            client.Write(Encoding.UTF8.GetBytes(command));
            client.Flush();
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            Log.Write("mpv command failed: " + e.Message);
        }
    }, TaskScheduler.Default);
}
