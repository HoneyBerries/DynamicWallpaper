namespace DynamicWallpaper.Core;

/// <summary>Held while using the settings file, so that the tray app and the settings program take turns.</summary>
internal sealed class FileGate : IDisposable
{
    readonly Mutex? mutex;
    readonly bool held;

    public FileGate()
    {
        try
        {
            mutex = new Mutex(false, "DynamicWallpaper.SettingsFile");
            held = mutex.WaitOne(3000);
        }
        catch (AbandonedMutexException) { held = true; } // the other program died while holding it
        // For example when the other program runs as administrator. Better to go without turns than to fail.
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException) { }
    }

    public void Dispose()
    {
        if (held) mutex!.ReleaseMutex();
        mutex?.Dispose();
    }
}
