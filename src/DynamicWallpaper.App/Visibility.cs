using System.Runtime.InteropServices;
using DynamicWallpaper.Core;
using static DynamicWallpaper.App.Native;

namespace DynamicWallpaper.App;

/// <summary>Works out how much of each monitor is hidden behind other windows.</summary>
internal static class Visibility
{
    public static List<RectI> OpenWindows()
    {
        var result = new List<RectI>();
        EnumWindows((hwnd, _) =>
        {
            if (!Counts(hwnd)) return true;
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) == 0)
                result.Add(new RectI(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    // The one rule for which windows can hide the wallpaper.
    static bool Counts(IntPtr hwnd) =>
        IsWindowVisible(hwnd) && !IsIconic(hwnd) && !IsOverlay(hwnd)
        && !(DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0)
        && ClassName(hwnd) is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame"
            or "WindowsDashboard" or "NotifyIconOverflowWindow" or "CEF-OSC-WIDGET");

    // Invisible helper windows from overlays and tools must not count, or the wallpaper stays frozen.
    static bool IsOverlay(IntPtr hwnd)
    {
        long ex = ExStyle(hwnd);
        if ((ex & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW)) != 0) return true;
        if ((ex & WS_EX_NOACTIVATE) != 0 && (ex & WS_EX_APPWINDOW) == 0) return true;
        if ((ex & WS_EX_LAYERED) != 0 && GetLayeredWindowAttributes(hwnd, out _, out var alpha, out var flags)
            && (flags & LWA_ALPHA) != 0 && alpha == 0) return true;
        return Title(hwnd).Length == 0;
    }

    /// <summary>Names the windows on a monitor, so a log can explain why a wallpaper paused.</summary>
    public static string Describe(RectI screen)
    {
        var names = new List<string>();
        EnumWindows((hwnd, _) =>
        {
            if (Counts(hwnd) && GetWindowRect(hwnd, out var r)
                && new RectI(r.Left, r.Top, r.Right, r.Bottom).Intersect(screen).Area > screen.Area / 4)
                names.Add(ClassName(hwnd));
            return names.Count < 12;
        }, IntPtr.Zero);
        return string.Join(", ", names);
    }

    /// <summary>True while a game or presentation owns the screen.</summary>
    public static bool ExclusiveFullScreen() =>
        SHQueryUserNotificationState(out int state) == 0 && state is 3 or 4; // D3D full screen, presentation mode
}
