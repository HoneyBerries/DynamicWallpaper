using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using DynamicWallpaper.App.Desktop;

namespace DynamicWallpaper.App.Players;

/// <summary>Plays video, GIFs and pictures with mpv in its own process.</summary>
internal sealed class MpvPlayer(string mpvPath, string file, LibraryItem options, int volume) : IPlayer
{
    readonly string pipe = "dynamicwallpaper-mpv-" + Guid.NewGuid().ToString("N");
    Process? process;
    Task commands = Task.CompletedTask;
    bool disposed;

    public IntPtr Window { get; private set; }
    public bool HasExited => process is null || process.HasExited;

    public static string? FindMpv()
    {
        // Only our own folders: launcher-style installs on PATH start mpv as a second process we cannot track.
        var folders = new[] { Path.Combine(AppContext.BaseDirectory, "mpv"), AppContext.BaseDirectory };
        return folders.Select(f => Path.Combine(f, "mpv.exe")).FirstOrDefault(File.Exists);
    }

    public async Task<bool> StartAsync(bool paused)
    {
        var info = new ProcessStartInfo(mpvPath) { UseShellExecute = false };
        foreach (var arg in Mpv.Arguments(file, pipe, options, volume, paused)) info.ArgumentList.Add(arg);
        var started = Process.Start(info);
        if (started is null) return false;
        process = started;
        JobObject.Add(started);

        for (int i = 0; i < 200 && !disposed && !started.HasExited; i++)
        {
            Window = FindWindowTitled(pipe);
            if (Window != IntPtr.Zero)
            {
                await Task.Delay(300); // let mpv finish placing its window before we move it
                return !disposed;
            }
            await Task.Delay(50);
        }
        if (!disposed)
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

    public void SetPaused(bool paused) => Send(Mpv.SetPause(paused));

    public void SetMuted(bool muted) => Send(Mpv.SetMute(muted));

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

    public void Dispose()
    {
        disposed = true;
        if (process is null) return;
        try
        {
            if (!process.HasExited) process.Kill(true);
            process.WaitForExit(2000);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
        process.Dispose();
        process = null;
    }
}
