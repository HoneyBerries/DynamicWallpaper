namespace DynamicWallpaper.App.Shell;

/// <summary>Hidden top-level window that notices when Explorer restarts.</summary>
internal sealed class ShellWatcher : NativeWindow, IDisposable
{
    readonly uint taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    readonly Action restarted;
    uint explorer;

    public ShellWatcher(Action restarted)
    {
        this.restarted = restarted;
        explorer = ExplorerId();
        CreateHandle(new CreateParams());
    }

    static uint ExplorerId()
    {
        Native.GetWindowThreadProcessId(Native.FindWindow("Shell_TrayWnd", null), out var pid);
        return pid;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == (int)taskbarCreated)
        {
            // Windows also sends this on some screen scaling changes, so check Explorer really restarted.
            var now = ExplorerId();
            if (now != explorer) { explorer = now; restarted(); }
        }
        base.WndProc(ref m);
    }

    public void Dispose() => DestroyHandle();
}
