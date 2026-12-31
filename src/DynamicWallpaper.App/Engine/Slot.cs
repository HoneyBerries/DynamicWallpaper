namespace DynamicWallpaper.App.Engine;

/// <summary>One monitor's place for a wallpaper: its player, and how starting it has gone so far.</summary>
internal sealed class Slot
{
    public required PlayerSpec Spec;
    public Player? Player;
    public Player? Previous; // stays on screen until the new player is ready
    public bool Starting, Ready, Paused, Warned;
    public int Failures;
    public bool? SentMute;
    public DateTime RetryAfter, StartedAt;

    /// <summary>A slot that takes over whatever its monitor is showing now, to switch without a gap.</summary>
    public static Slot Replacing(Slot? old, PlayerSpec spec)
    {
        var slot = new Slot { Spec = spec };
        if (old is null) return slot;
        // While one is still fading in over another, hand on the one underneath, which is fully visible.
        if (old.Ready && old.Previous is null)
        {
            slot.Previous = old.Player;
            old.Player = null;
        }
        else
        {
            slot.Previous = old.Previous;
            old.Previous = null;
        }
        slot.Previous?.SetMuted(true);
        return slot;
    }

    public void RetryNow()
    {
        Failures = 0;
        RetryAfter = default;
    }

    /// <summary>Closes the player, to be started again after a wait that grows with the failures.</summary>
    public void Drop(bool countFailure)
    {
        Player?.Dispose();
        Player = null;
        Ready = false;
        SentMute = null;
        Paused = false;
        Failures = countFailure ? Failures + 1 : 0;
        if (Failures == 0) Warned = false;
        // The old wallpaper stays through a passing failure, but not for a new one that will not start.
        if (Failures >= 3) DropPrevious();
        var wait = Failures < 3 ? TimeSpan.FromSeconds(2) : Failures < 6 ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(5);
        RetryAfter = DateTime.UtcNow + wait;
    }

    public void DropPrevious()
    {
        Previous?.Dispose();
        Previous = null;
    }

    /// <summary>Closes everything, when the slot itself is no longer wanted.</summary>
    public void Close()
    {
        Player?.Dispose();
        Previous?.Dispose();
    }
}
