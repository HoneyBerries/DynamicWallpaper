using DynamicWallpaper.Core;

namespace DynamicWallpaper.App;

/// <summary>Test 1: a plain coloured window behind the icons, with no video or web parts involved.</summary>
internal static class DesktopTest
{
    public static void Run()
    {
        var layer = Desktop.FindLayer();
        var forms = new List<Form>();
        var colours = new[] { Color.MediumPurple, Color.Teal, Color.Coral, Color.SteelBlue };
        bool ok = layer is not null;

        if (layer is not null)
        {
            int i = 0;
            foreach (var screen in Screen.AllScreens)
            {
                var form = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    BackColor = colours[i++ % colours.Length],
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Bounds = new Rectangle(-32000, -32000, 100, 100),
                };
                form.Show();
                var b = screen.Bounds;
                ok &= Desktop.Attach(form.Handle, layer, new RectI(b.Left, b.Top, b.Right, b.Bottom));
                form.Invalidate();
                forms.Add(form);
            }
        }

        MessageBox.Show(
            ok ? "Each monitor's desktop should now be a solid colour, with your icons on top and still clickable.\n\nTry Win+D, then press OK to end the test."
               : "The test could not attach to the desktop. Please send the log file:\n" + Log.FilePath,
            "Dynamic Wallpaper desktop test", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button1);

        foreach (var form in forms) form.Dispose();
        Desktop.Restore(layer);
    }
}
