using System.ComponentModel;
using System.Diagnostics;

namespace DynamicWallpaper.App.Players;

/// <summary>A wallpaper drawn by a helper process, which lives exactly as long as this object.</summary>
internal abstract class Player : IDisposable
{
    Process? process;

    public IntPtr Window { get; protected set; }
    public bool HasExited => process is null || process.HasExited;
    protected bool Disposed { get; private set; }

    public abstract Task<bool> StartAsync(bool paused);
    public abstract void SetPaused(bool paused);
    public abstract void SetMuted(bool muted);

    protected Process? Launch(ProcessStartInfo info)
    {
        if (Disposed) return null; // closed while we were still getting ready
        process = Process.Start(info);
        if (process is not null) JobObject.Add(process);
        return process;
    }

    /// <summary>The helper's standard input, if it was redirected and the helper is still ours.</summary>
    protected StreamWriter? Input => process?.StandardInput;

    /// <summary>Called once the helper is gone, to give back anything it was holding.</summary>
    protected virtual void Released() { }

    public void Dispose()
    {
        Disposed = true;
        if (process is not null)
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
                process.WaitForExit(2000);
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException) { }
            process.Dispose();
            process = null;
        }
        Released();
    }
}
