using System.Diagnostics;

namespace DynamicWallpaper.App.Players;

/// <summary>
/// Shows web pages with the separate DynamicWallpaper.WebPlayer program. Given <paramref name="media"/>,
/// the source is a video or picture and is shown in a page made for it.
/// </summary>
internal sealed class WebPlayer(string source, string monitor, bool silent, bool scripts, bool internet, LibraryItem? media = null) : Player
{
    string? profile;

    protected override void Released()
    {
        if (profile is not null) WebProfiles.Release(profile);
        profile = null;
    }

    public override async Task<bool> StartAsync(bool paused)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "DynamicWallpaper.WebPlayer.exe");
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        var name = profile = WebProfiles.Take(monitor, source, media is not null);
        if (media is null) info.ArgumentList.Add(source);
        else
        {
            var page = Path.Combine(AppPaths.DataFolder, "pages", name + ".html");
            Directory.CreateDirectory(Path.GetDirectoryName(page)!);
            await File.WriteAllTextAsync(page, MediaPage.Build(source, media, silent));
            info.ArgumentList.Add(page);
            info.ArgumentList.Add("--media");
            if (!silent) info.ArgumentList.Add("--sound");
        }
        info.ArgumentList.Add("--profile=" + name);
        info.ArgumentList.Add("--thumbnail=" + AppPaths.ThumbnailFile(source));
        info.ArgumentList.Add("--mute"); // unmuted later by SetMuted if this monitor should play sound
        if (scripts) info.ArgumentList.Add("--scripts");
        if (internet) info.ArgumentList.Add("--internet");
        var process = Launch(info);
        if (process is null) return false;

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

    public override void SetPaused(bool paused) => Send(paused ? "pause" : "resume");

    public override void SetMuted(bool muted) => Send(muted || silent ? "mute" : "unmute");

    void Send(string command)
    {
        try { Input?.WriteLine(command); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { Log.Write("Web player command failed: " + e.Message); }
    }
}
