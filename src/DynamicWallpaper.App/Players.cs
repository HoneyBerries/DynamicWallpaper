using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using DynamicWallpaper.Core;

namespace DynamicWallpaper.App;

internal interface IPlayer : IDisposable
{
    IntPtr Window { get; }
    bool HasExited { get; }
    Task<bool> StartAsync(bool paused);
    void SetPaused(bool paused);
}

/// <summary>Plays video, GIFs and pictures with mpv in its own process.</summary>
internal sealed class MpvPlayer(string mpvPath, string file, int volume) : IPlayer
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
        foreach (var arg in Mpv.Arguments(file, pipe, volume, paused)) info.ArgumentList.Add(arg);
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
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process.Dispose();
        process = null;
    }
}

/// <summary>Shows web pages with the separate DynamicWallpaper.WebPlayer program.</summary>
internal sealed class WebPlayer(string source, string monitor, bool muted, bool scripts, bool internet) : IPlayer
{
    Process? process;

    public IntPtr Window { get; private set; }
    public bool HasExited => process is null || process.HasExited;

    public async Task<bool> StartAsync(bool paused)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "DynamicWallpaper.WebPlayer.exe");
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        info.ArgumentList.Add(source);
        // One browser profile per monitor, so closing one player cannot take down another.
        info.ArgumentList.Add("--profile=" + new string(monitor.Where(char.IsLetterOrDigit).ToArray()));
        if (muted) info.ArgumentList.Add("--mute");
        if (scripts) info.ArgumentList.Add("--scripts");
        if (internet) info.ArgumentList.Add("--internet");
        process = Process.Start(info);
        if (process is null) return false;
        JobObject.Add(process);

        var read = process.StandardOutput.ReadLineAsync();
        if (await Task.WhenAny(read, Task.Delay(45000)) != read) { Log.Write("Web player timed out"); return false; }
        var line = await read;
        if (line is null || !line.StartsWith("HWND ") || !long.TryParse(line[5..], out var handle))
        {
            Log.Write("Web player failed: " + line);
            return false;
        }
        Window = new IntPtr(handle);
        if (paused) SetPaused(true);
        return true;
    }

    public void SetPaused(bool paused)
    {
        try { process?.StandardInput.WriteLine(paused ? "pause" : "resume"); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { Log.Write("Web player command failed: " + e.Message); }
    }

    public void Dispose()
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited) process.Kill(true);
            process.WaitForExit(2000);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        process.Dispose();
        process = null;
    }
}
