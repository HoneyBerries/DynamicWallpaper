using System.Diagnostics;

namespace DynamicWallpaper.App.Players;

/// <summary>Shows web pages with the separate DynamicWallpaper.WebPlayer program.</summary>
internal sealed class WebPlayer(string source, string monitor, bool silent, bool scripts, bool internet) : IPlayer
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
        info.ArgumentList.Add("--mute"); // unmuted later by SetMuted if this monitor should play sound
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

    public void SetPaused(bool paused) => Send(paused ? "pause" : "resume");

    public void SetMuted(bool muted) => Send(muted || silent ? "mute" : "unmute");

    void Send(string command)
    {
        try { process?.StandardInput.WriteLine(command); }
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
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
        process.Dispose();
        process = null;
    }
}
