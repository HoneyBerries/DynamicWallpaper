namespace DynamicWallpaper.App.Players;

internal interface IPlayer : IDisposable
{
    IntPtr Window { get; }
    bool HasExited { get; }
    Task<bool> StartAsync(bool paused);
    void SetPaused(bool paused);
    void SetMuted(bool muted);
}
