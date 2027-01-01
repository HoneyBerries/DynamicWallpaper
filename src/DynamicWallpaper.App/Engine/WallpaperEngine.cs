namespace DynamicWallpaper.App.Engine;

/// <summary>Keeps one player per monitor (or one spanning them all) running, attached and paused when it should be. Runs on the UI thread.</summary>
internal sealed class WallpaperEngine : IDisposable
{
    readonly List<Slot> slots = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 500 };
    readonly SystemState system = new();
    readonly Random random = new();
    DesktopLayer.Layer? layer;
    AppSettings settings = new();
    string? playlistCurrent;
    DateTime nextChange, nextLayerSearch;
    bool disposed, applied, muted, manuallyPaused, night;

    public event Action<string>? Problem;

    public WallpaperEngine()
    {
        timer.Tick += (_, _) => Tick();
        system.Woke += RetryNow;
    }

    // After sleep or unlock, whatever made a player fail has often passed.
    void RetryNow()
    {
        foreach (var slot in slots) slot.RetryNow();
        nextLayerSearch = default;
    }

    public bool ManuallyPaused
    {
        get => manuallyPaused;
        set { manuallyPaused = value; if (timer.Enabled) Tick(); }
    }

    public bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            SendMute();
        }
    }

    // The same file on several monitors must play its sound only once, on the first monitor that is playing it.
    void SendMute()
    {
        foreach (var slot in slots.Where(s => s.Ready))
        {
            // If every copy is paused, keep the first as owner, so that resuming does not double the sound.
            var copies = slots.Where(s => s.Spec.Source == slot.Spec.Source && s.Ready).ToList();
            var owner = copies.FirstOrDefault(s => !s.Paused) ?? copies[0];
            bool mute = muted || owner != slot;
            if (slot.SentMute == mute) continue;
            slot.SentMute = mute;
            slot.Player!.SetMuted(mute);
        }
    }

    /// <summary>Uses new settings, restarting only the players that are affected.</summary>
    public void Apply(AppSettings newSettings)
    {
        // A mute made from the tray or keyboard stays until the "mute all" setting itself changes.
        if (!applied || newSettings.MuteAll != settings.MuteAll) muted = newSettings.MuteAll;
        var previous = settings.Playlist;
        var shown = playlistCurrent;
        settings = newSettings;
        var playlist = settings.Playlist;
        if (!playlist.Enabled || playlist.Items.Count == 0) playlistCurrent = null;
        else if (playlistCurrent is null || !playlist.Items.Contains(playlistCurrent, StringComparer.OrdinalIgnoreCase))
        {
            playlistCurrent = PlaylistRotation.Next(playlist.Items, null, playlist.Shuffle, random);
        }
        // Saving an unrelated setting must not restart the countdown.
        if (!applied || playlist.Enabled != previous.Enabled || playlist.IntervalMinutes != previous.IntervalMinutes || playlistCurrent != shown)
            nextChange = DateTime.UtcNow.AddMinutes(playlist.IntervalMinutes);
        applied = true;
        Reconcile();
    }

    public void NextWallpaper()
    {
        var playlist = settings.Playlist;
        if (!playlist.Enabled) return;
        playlistCurrent = PlaylistRotation.Next(playlist.Items, playlistCurrent, playlist.Shuffle, random);
        nextChange = DateTime.UtcNow.AddMinutes(playlist.IntervalMinutes);
        Reconcile();
    }

    /// <summary>Closes every player and starts again, after Explorer restarts or on request.</summary>
    public void Restart()
    {
        StopAll();
        Reconcile();
    }

    void Reconcile()
    {
        night = settings.Night.IsNow();
        var screens = Screen.AllScreens;
        (string Monitor, RectI Bounds)[] surfaces = settings.Span && screens.Length > 1
            ? [(AppSettings.SpanMonitor, screens.Select(s => s.Bounds.ToRectI()).Aggregate((all, next) => all.Union(next)))]
            : screens.Select(s => (s.DeviceName, s.Bounds.ToRectI())).ToArray();
        var wanted = surfaces.Select(s => settings.SourceFor(s.Monitor, playlistCurrent, night) is { } source
            ? PlayerFactory.SpecFor(source, s.Monitor, s.Bounds, settings) : null).OfType<PlayerSpec>().ToList();
        // Keep monitor order, so that the sound stays on the first monitor.
        var ordered = wanted.Select(spec => slots.FirstOrDefault(s => s.Spec == spec)
            ?? Slot.Replacing(slots.FirstOrDefault(s => s.Spec.Monitor == spec.Monitor), spec)).ToList();
        foreach (var slot in slots.Except(ordered).ToList()) slot.Close();
        slots.Clear();
        slots.AddRange(ordered);
        RetryNow();
        SendMute();

        if (slots.Count == 0)
        {
            StopAll();
            // Keep watching the clock: there may be something to show when night starts or ends.
            if (settings.Night.Enabled) timer.Start();
            return;
        }
        timer.Start();
        Tick();
    }

    void Tick()
    {
        if (disposed) return;
        if (settings.Night.IsNow() != night)
        {
            Reconcile();
            return;
        }
        if (slots.Count == 0) return; // only waiting for night to start or end
        if (layer is null)
        {
            // Asking a hung Explorer blocks this thread, so wait a while between tries.
            if (DateTime.UtcNow < nextLayerSearch) return;
            layer = DesktopLayer.FindLayer();
            if (layer is null)
            {
                nextLayerSearch = DateTime.UtcNow.AddSeconds(5);
                return;
            }
        }

        var pause = settings.Pause;
        var state = system.Read(pause, manuallyPaused);
        // Listing windows is wasted work when something else pauses everything anyway.
        var windows = pause.WhenCovered && PausePolicy.Reason(state, pause) is null ? Visibility.OpenWindows() : new List<RectI>();
        double Covered(Screen s) => Coverage.CoveredFraction(s.WorkingArea.ToRectI(), windows);
        // Optionally treat one hidden monitor as all of them hidden.
        bool anyHidden = pause.AllMonitors && Screen.AllScreens.Any(s => Covered(s) >= pause.CoverThreshold);
        bool allPaused = true;

        foreach (var slot in slots.ToList())
        {
            // A spanning wallpaper is hidden only when every monitor is.
            var screens = slot.Spec.Monitor == AppSettings.SpanMonitor
                ? Screen.AllScreens
                : Screen.AllScreens.Where(s => s.DeviceName == slot.Spec.Monitor).ToArray();
            if (screens.Length == 0) continue;
            var reason = PausePolicy.Reason(state with { CoveredFraction = anyHidden ? 1 : screens.Min(Covered) }, pause);
            allPaused &= reason is not null;
            bool stop = reason is not null && pause.StopInsteadOfPause;
            if (stop) slot.DropPrevious();

            if (slot.Ready)
            {
                var player = slot.Player!;
                if (player.HasExited || !DesktopLayer.IsStillAttached(player.Window, layer))
                {
                    Log.Write($"Player on {slot.Spec.Monitor} was lost; restarting");
                    slot.Drop(countFailure: DateTime.UtcNow - slot.StartedAt < TimeSpan.FromMinutes(1));
                    if (slot.GivenUp) Warn(slot, $"{Path.GetFileName(slot.Spec.Source)} keeps stopping. See the log for details.");
                    layer = DesktopLayer.FindLayer();
                    if (layer is null) return;
                    continue;
                }
                if (stop)
                {
                    Log.Write($"Stopping {slot.Spec.Monitor}: {reason}");
                    slot.Drop(countFailure: false);
                    continue;
                }
                if (layer.Raised && !Native.IsWindow(layer.IconView)) layer = DesktopLayer.FindLayer();
                if (layer is null) return;
                DesktopLayer.KeepPlaced(player.Window, layer, slot.Spec.Bounds);
                DesktopLayer.FixOrder(player.Window, layer);
                if ((reason is not null) != slot.Paused)
                {
                    slot.Paused = reason is not null;
                    Log.Write(slot.Paused
                        ? $"Pausing {slot.Spec.Monitor}: {reason}; windows: {Visibility.Describe(screens[0].WorkingArea.ToRectI())}"
                        : $"Resuming {slot.Spec.Monitor}");
                    player.SetPaused(slot.Paused);
                }
            }
            else if (!stop && !slot.Starting && DateTime.UtcNow >= slot.RetryAfter)
            {
                _ = StartAsync(slot);
            }
        }

        SendMute();

        // The playlist waits while nobody can see it.
        if (settings.Playlist.Enabled && !allPaused && DateTime.UtcNow >= nextChange) NextWallpaper();
    }

    async Task StartAsync(Slot slot)
    {
        slot.Starting = true;
        Player? player = null;
        try
        {
            (player, var problem) = PlayerFactory.Create(slot.Spec);
            if (player is null)
            {
                slot.Unavailable();
                Warn(slot, problem!);
                return;
            }
            slot.Player = player;
            bool started = await player.StartAsync();
            // Settings may have changed while we were waiting.
            if (disposed || !slots.Contains(slot)) { player.Dispose(); return; }
            bool fade = slot.Previous is not null && layer is { Raised: true };
            if (!started || layer is null || !DesktopLayer.Attach(player.Window, layer, slot.Spec.Bounds, visible: !fade))
            {
                slot.Drop(countFailure: true);
                if (slot.GivenUp) Warn(slot, $"Could not show {Path.GetFileName(slot.Spec.Source)}. See the log for details.");
                return;
            }
            slot.Paused = false;
            slot.StartedAt = DateTime.UtcNow;
            slot.Ready = true; // the next tick pauses it or lets it be heard
            if (slot.Previous is null) return;
            await Task.Delay(200); // give the new player time to paint
            if (fade) await DesktopLayer.FadeIn(player.Window);
            slot.DropPrevious();
        }
        catch (Exception e)
        {
            Log.Write("Start failed: " + e);
            player?.Dispose();
            if (disposed || !slots.Contains(slot)) return;
            slot.Drop(countFailure: true);
            Warn(slot, "Could not start the wallpaper: " + e.Message);
        }
        finally { slot.Starting = false; }
    }

    // Once per run of failures, not at every retry.
    void Warn(Slot slot, string message)
    {
        if (slot.Warned) return;
        slot.Warned = true;
        Problem?.Invoke(message);
    }

    void StopAll()
    {
        timer.Stop();
        foreach (var slot in slots) slot.Close();
        slots.Clear();
        DesktopLayer.Restore(layer);
        layer = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        StopAll();
        system.Dispose();
        timer.Dispose();
    }
}
