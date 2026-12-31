using static DynamicWallpaper.App.Desktop.Native;

namespace DynamicWallpaper.App.Desktop;

/// <summary>
/// Puts a window behind the desktop icons. This relies on undocumented Explorer behaviour,
/// so all of it is kept in this one file.
/// </summary>
internal static class DesktopLayer
{
    /// <summary>The window we parented to, plus what is needed to keep the order right.</summary>
    public sealed record Layer(IntPtr Parent, IntPtr IconView, bool Raised);

    public static Layer? FindLayer()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) { Log.Write("Desktop: Progman not found"); return null; }

        // Windows 11 24H2 and later ("raised desktop") is recognised by this style, not by version number.
        bool raised = (ExStyle(progman) & WS_EX_NOREDIRECTIONBITMAP) != 0;

        // Ask Explorer to split the icons from the background picture.
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out _);

        if (raised)
        {
            var icons = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (icons != IntPtr.Zero) return new Layer(progman, icons, true);
            Log.Write("Desktop: raised layout but no icon view under Progman; will retry");
            return null;
        }

        var workerW = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            if (FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                workerW = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return workerW == IntPtr.Zero;
        }, IntPtr.Zero);
        if (workerW == IntPtr.Zero) workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);

        if (workerW != IntPtr.Zero) return new Layer(workerW, IntPtr.Zero, false);
        Log.Write("Desktop: no wallpaper layer found");
        return null;
    }

    /// <summary>
    /// Moves a top-level window behind the icons so that it fills the given screen rectangle.
    /// On the new layout it can start invisible, ready for <see cref="FadeIn"/>.
    /// </summary>
    public static bool Attach(IntPtr window, Layer layer, RectI screen, bool visible = true)
    {
        long style = Style(window);
        style &= ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_MINIMIZE);
        SetWindowLongPtr(window, GWL_STYLE, new IntPtr(style | WS_CHILD));

        long ex = ExStyle(window);
        ex = (ex & ~WS_EX_APPWINDOW) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        if (layer.Raised) ex |= WS_EX_LAYERED;
        SetWindowLongPtr(window, GWL_EXSTYLE, new IntPtr(ex));
        // The layered style must be set up before parenting.
        if (layer.Raised && !SetLayeredWindowAttributes(window, 0, visible ? (byte)255 : (byte)0, LWA_ALPHA))
            Log.Write($"Desktop: layered attributes failed ({System.Runtime.InteropServices.Marshal.GetLastWin32Error()})");

        SetParent(window, layer.Parent);
        if (GetAncestor(window, GA_PARENT) != layer.Parent)
        {
            Log.Write($"Desktop: SetParent failed ({System.Runtime.InteropServices.Marshal.GetLastWin32Error()})");
            return false;
        }

        Place(window, layer, screen, layer.Raised ? layer.IconView : IntPtr.Zero,
            SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
        FixOrder(window, layer);
        Log.Write($"Desktop: attached {window:X} ({(layer.Raised ? "new" : "classic")} layout) at {screen}");
        return true;
    }

    /// <summary>New layout only: fades a window in over whatever is behind it.</summary>
    public static async Task FadeIn(IntPtr window)
    {
        const int steps = 20;
        for (int step = 1; step <= steps; step++)
        {
            SetLayeredWindowAttributes(window, 0, (byte)(255 * step / steps), LWA_ALPHA);
            await Task.Delay(20);
        }
    }

    /// <summary>On the new layout keep the order: icons, then our windows, then Explorer's wallpaper.</summary>
    public static void FixOrder(IntPtr window, Layer layer)
    {
        if (!layer.Raised) return;
        const uint flags = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS;
        var workerW = FindWindowEx(layer.Parent, IntPtr.Zero, "WorkerW", null);

        // Only move things when the order is actually wrong: below the icons and above WorkerW.
        bool inPlace = false;
        for (var next = GetWindow(layer.IconView, GW_HWNDNEXT); next != IntPtr.Zero && next != workerW; next = GetWindow(next, GW_HWNDNEXT))
            if (next == window) { inPlace = true; break; }
        if (!inPlace) SetWindowPos(window, layer.IconView, 0, 0, 0, 0, flags);
        if (workerW != IntPtr.Zero && GetWindow(workerW, GW_HWNDNEXT) != IntPtr.Zero)
            SetWindowPos(workerW, HWND_BOTTOM, 0, 0, 0, 0, flags);
    }

    /// <summary>Puts the window back if something (mpv itself, a scaling change) moved or resized it.</summary>
    public static void KeepPlaced(IntPtr window, Layer layer, RectI screen)
    {
        if (!GetWindowRect(window, out var r) || r.ToRectI() == screen) return;
        Place(window, layer, screen, IntPtr.Zero, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    // Screen coordinates have to be translated into the parent's.
    static void Place(IntPtr window, Layer layer, RectI screen, IntPtr after, uint flags)
    {
        var origin = new POINT { X = screen.Left, Y = screen.Top };
        MapWindowPoints(IntPtr.Zero, layer.Parent, ref origin, 1);
        SetWindowPos(window, after, origin.X, origin.Y, screen.Width, screen.Height, flags);
    }

    public static bool IsStillAttached(IntPtr window, Layer layer) =>
        IsWindow(window) && IsWindow(layer.Parent) && GetAncestor(window, GA_PARENT) == layer.Parent;

    /// <summary>Old layout only: redraws the normal wallpaper so no frozen frame is left behind.</summary>
    public static void Restore(Layer? layer)
    {
        // Never do this on the new layout: it destroys Explorer's wallpaper window.
        if (layer is { Raised: false }) SystemParametersInfo(0x0014, 0, null, 0x01);
    }
}
