using DynamicWallpaper.Core;
using Microsoft.Win32;

namespace DynamicWallpaper.App;

/// <summary>Keeps one player per monitor running, attached and paused when it should be. Runs on the UI thread.</summary>
internal sealed class WallpaperManager : IDisposable
{
    sealed class Slot
    {
        public required string Monitor;
        public required MonitorWallpaper Wallpaper;
        public required bool Muted;
        public IPlayer? Player;
        public bool Starting, Ready, Paused;
        public int Failures;
        public DateTime RetryAfter, StartedAt;
        public RectI Bounds;
    }

    readonly List<Slot> slots = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    Desktop.Layer? layer;
    bool locked, disposed;

    public AppSettings Settings { get; set; }
    public bool ManuallyPaused { get; set; }
    public event Action<string>? Problem;

    public WallpaperManager(AppSettings settings)
    {
        Settings = settings;
        timer.Tick += (_, _) => Tick();
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) locked = true;
        else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect) locked = false;
    }

    /// <summary>Closes every player and starts again from the settings.</summary>
    public void Reload()
    {
        StopAll();
        layer = Desktop.FindLayer();
        bool audioTaken = false;
        foreach (var screen in Screen.AllScreens)
        {
            var wallpaper = Settings.For(screen.DeviceName);
            if (wallpaper is null) continue;
            // The same file on several monitors must not play its sound several times.
            bool shared = !Settings.Monitors.ContainsKey(screen.DeviceName);
            bool muted = wallpaper.Volume <= 0 || (shared && audioTaken);
            if (shared) audioTaken = true;
            slots.Add(new Slot { Monitor = screen.DeviceName, Wallpaper = wallpaper, Muted = muted });
        }
        timer.Start();
        Tick();
    }

    void Tick()
    {
        if (disposed) return;
        layer ??= slots.Count > 0 ? Desktop.FindLayer() : null;
        if (layer is null) return;

        var windows = Settings.PauseWhenCovered ? Visibility.OpenWindows() : new List<RectI>();
        bool fullScreen = Settings.PauseWhenCovered && Visibility.ExclusiveFullScreen();
        bool battery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;

        // Optionally treat one hidden monitor as all of them hidden.
        bool anyHidden = Settings.PauseAllMonitors && Screen.AllScreens.Any(
            s => Coverage.CoveredFraction(ToRect(s.WorkingArea), windows) >= Settings.CoverThreshold);

        foreach (var slot in slots.ToList())
        {
            var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == slot.Monitor);
            if (screen is null) continue;
            var area = ToRect(screen.WorkingArea);
            double covered = anyHidden ? 1 : Coverage.CoveredFraction(area, windows);
            bool pause = PausePolicy.ShouldPause(new(ManuallyPaused, locked, battery, fullScreen, covered), Settings);

            if (slot.Ready)
            {
                var player = slot.Player!;
                if (player.HasExited || !Desktop.IsStillAttached(player.Window, layer))
                {
                    Log.Write($"Player on {slot.Monitor} was lost; restarting");
                    Drop(slot, countFailure: DateTime.UtcNow - slot.StartedAt < TimeSpan.FromMinutes(1));
                    if (slot.Failures >= 3) Problem?.Invoke($"{Path.GetFileName(slot.Wallpaper.Source)} keeps stopping. See the log for details.");
                    layer = Desktop.FindLayer();
                    if (layer is null) return;
                    continue;
                }
                if (layer.Raised && !Native.IsWindow(layer.IconView)) layer = Desktop.FindLayer();
                if (layer is null) return;
                Desktop.KeepPlaced(player.Window, layer, slot.Bounds);
                Desktop.FixOrder(player.Window, layer);
                if (pause != slot.Paused)
                {
                    slot.Paused = pause;
                    if (pause) Log.Write($"Pausing {slot.Monitor}: covered {covered:P0}, locked {locked}, battery {battery}, full screen {fullScreen}; windows: {Visibility.Describe(area)}");
                    player.SetPaused(pause);
                }
            }
            else if (!slot.Starting && slot.Failures < 3 && DateTime.UtcNow >= slot.RetryAfter)
            {
                _ = StartAsync(slot, ToRect(screen.Bounds));
            }
        }
    }

    async Task StartAsync(Slot slot, RectI bounds)
    {
        slot.Starting = true;
        IPlayer? player = null;
        try
        {
            player = Create(slot);
            if (player is null) { slot.Failures = 3; return; }
            slot.Player = player;
            bool started = await player.StartAsync(paused: false);
            // Settings may have changed while we were waiting.
            if (disposed || !slots.Contains(slot)) { player.Dispose(); return; }
            if (!started || layer is null || !Desktop.Attach(player.Window, layer, bounds))
            {
                Drop(slot, countFailure: true);
                if (slot.Failures >= 3) Problem?.Invoke($"Could not show {Path.GetFileName(slot.Wallpaper.Source)}. See the log for details.");
                return;
            }
            slot.Paused = false;
            slot.Bounds = bounds;
            slot.StartedAt = DateTime.UtcNow;
            slot.Ready = true;
        }
        catch (Exception e)
        {
            Log.Write("Start failed: " + e);
            player?.Dispose();
            if (disposed || !slots.Contains(slot)) return;
            Drop(slot, countFailure: true);
            Problem?.Invoke("Could not start the wallpaper: " + e.Message);
        }
        finally { slot.Starting = false; }
    }

    IPlayer? Create(Slot slot)
    {
        var source = slot.Wallpaper.Source;
        var kind = WallpaperSource.Classify(source);
        if (kind is WallpaperKind.Video or WallpaperKind.WebPage && !File.Exists(source))
        {
            Problem?.Invoke("File not found: " + source);
            return null;
        }
        switch (kind)
        {
            case WallpaperKind.Video:
                var mpv = MpvPlayer.FindMpv();
                if (mpv is not null) return new MpvPlayer(mpv, source, slot.Muted ? 0 : slot.Wallpaper.Volume);
                Problem?.Invoke("mpv.exe was not found. Put it in the 'mpv' folder next to DynamicWallpaper.exe (see README).");
                return null;
            case WallpaperKind.WebPage or WallpaperKind.WebUrl:
                if (kind == WallpaperKind.WebPage && !WallpaperSource.HasOwnFolder(source))
                {
                    Problem?.Invoke("Put the web page in a folder of its own, not directly in a drive, your user folder, Downloads, Desktop or Documents.");
                    return null;
                }
                return new WebPlayer(source, slot.Monitor, slot.Muted, Settings.AllowWebScripts, Settings.AllowWebInternet);
            default:
                Problem?.Invoke("Unsupported file type: " + source);
                return null;
        }
    }

    static void Drop(Slot slot, bool countFailure)
    {
        slot.Player?.Dispose();
        slot.Player = null;
        slot.Ready = false;
        slot.Failures = countFailure ? slot.Failures + 1 : 0;
        slot.RetryAfter = DateTime.UtcNow.AddSeconds(2);
    }

    void StopAll()
    {
        timer.Stop();
        foreach (var slot in slots) slot.Player?.Dispose();
        slots.Clear();
        Desktop.Restore(layer);
        layer = null;
    }

    static RectI ToRect(Rectangle r) => new(r.Left, r.Top, r.Right, r.Bottom);

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        StopAll();
        timer.Dispose();
    }
}
