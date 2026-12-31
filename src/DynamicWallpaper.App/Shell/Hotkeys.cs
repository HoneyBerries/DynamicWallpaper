using System.Runtime.InteropServices;

namespace DynamicWallpaper.App.Shell;

/// <summary>Global shortcuts: Ctrl+Alt+Shift+P pause, +M mute, +N next wallpaper. Shift avoids AltGr, which Windows sees as Ctrl+Alt.</summary>
internal sealed class Hotkeys : NativeWindow, IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    const int WM_HOTKEY = 0x0312;
    const uint Alt = 1, Control = 2, Shift = 4, NoRepeat = 0x4000;
    static readonly Keys[] Bound = [Keys.P, Keys.M, Keys.N];

    readonly Action<Keys> pressed;
    bool enabled;

    public Hotkeys(Action<Keys> pressed)
    {
        this.pressed = pressed;
        CreateHandle(new CreateParams());
    }

    public bool Enabled
    {
        set
        {
            if (value == enabled) return;
            enabled = value;
            for (int i = 0; i < Bound.Length; i++)
            {
                if (!value) UnregisterHotKey(Handle, i);
                else if (!RegisterHotKey(Handle, i, Alt | Control | Shift | NoRepeat, (uint)Bound[i]))
                    Log.Write($"Shortcut Ctrl+Alt+Shift+{Bound[i]} is taken by another program");
            }
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) pressed(Bound[(int)m.WParam]);
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Enabled = false;
        DestroyHandle();
    }
}
