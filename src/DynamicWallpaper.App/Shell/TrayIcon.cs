namespace DynamicWallpaper.App.Shell;

/// <summary>The icon near the clock and its menu.</summary>
internal sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon icon;
    readonly ToolStripMenuItem pause, mute, next, change;
    readonly Action<string> choose;

    public TrayIcon(Action openSettings, Action<string> choose, WallpaperEngine engine, Action exit)
    {
        this.choose = choose;
        var menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        var open = menu.Items.Add("Open Dynamic Wallpaper", null, (_, _) => openSettings());
        open.Font = new Font(open.Font, FontStyle.Bold);
        menu.Items.Add(new ToolStripSeparator());
        pause = new ToolStripMenuItem("Pause", null, (_, _) => engine.ManuallyPaused = !engine.ManuallyPaused) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+P" };
        mute = new ToolStripMenuItem("Mute", null, (_, _) => engine.Muted = !engine.Muted) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+M" };
        next = new ToolStripMenuItem("Next wallpaper", null, (_, _) => engine.NextWallpaper()) { ShortcutKeyDisplayString = "Ctrl+Alt+Shift+N" };
        change = new ToolStripMenuItem("Change wallpaper");
        var list = (ToolStripDropDownMenu)change.DropDown;
        list.ShowImageMargin = false;
        list.ShowCheckMargin = true;
        menu.Items.AddRange([change, pause, mute, next]);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Restart wallpapers", null, (_, _) => engine.Restart());
        menu.Items.Add("Open log folder", null, (_, _) => Log.OpenFolder());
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
        FillList(settings);
    }

    // The first wallpapers of the library, ticked where one is chosen for all monitors.
    void FillList(AppSettings settings)
    {
        var old = change.DropDownItems.Cast<ToolStripItem>().ToList();
        change.DropDownItems.Clear();
        old.ForEach(item => item.Dispose());

        var current = settings.Playlist.Enabled ? null : settings.SourceFor(AppSettings.AllMonitors);
        foreach (var item in settings.Library.Take(25))
        {
            var source = item.Source;
            change.DropDownItems.Add(new ToolStripMenuItem(item.Name.Replace("&", "&&"), null, (_, _) => choose(source))
            {
                Checked = string.Equals(source, current, StringComparison.OrdinalIgnoreCase),
            });
        }
        change.Enabled = settings.Library.Count > 0;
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
