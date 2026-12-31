namespace DynamicWallpaper.App.Shell;

/// <summary>The icon near the clock and its menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon icon;
    readonly ToolStripMenuItem pause, mute, next;

    public TrayIcon(Action openSettings, WallpaperEngine engine, Action exit)
    {
        var menu = new ContextMenuStrip();
        var open = menu.Items.Add("Open Dynamic Wallpaper", null, (_, _) => openSettings());
        open.Font = new Font(open.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        pause = new ToolStripMenuItem("Pause", null, (_, _) => engine.ManuallyPaused = !engine.ManuallyPaused) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+P" };
        mute = new ToolStripMenuItem("Mute", null, (_, _) => engine.Muted = !engine.Muted) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+M" };
        next = new ToolStripMenuItem("Next wallpaper", null, (_, _) => engine.NextWallpaper()) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+N" };
        menu.Items.AddRange([pause, mute, next]);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Restart wallpapers", null, (_, _) => engine.Restart());
        menu.Items.Add("Open log folder", null, (_, _) => System.Diagnostics.Process.Start("explorer.exe", $"\"{Log.Folder}\"")?.Dispose());
        menu.Items.Add("Exit", null, (_, _) => exit());
        menu.Opening += (_, _) =>
        {
            pause.Checked = engine.ManuallyPaused;
            mute.Checked = engine.Muted;
        };

        icon = new NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application,
            Text = "Dynamic Wallpaper",
            ContextMenuStrip = menu,
        };
        icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) openSettings(); };
    }

    public void ShowMenu() => icon.ContextMenuStrip!.Show(new Point(300, 300));

    public void Update(AppSettings settings)
    {
        icon.Visible = settings.ShowTrayIcon;
        next.Enabled = settings.Playlist.Enabled && settings.Playlist.Items.Count > 1;
    }

    public void Warn(string message)
    {
        if (icon.Visible) icon.ShowBalloonTip(5000, "Dynamic Wallpaper", message, ToolTipIcon.Warning);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }
}
