using DynamicWallpaper.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace DynamicWallpaper.WebPlayer;

/// <summary>
/// One web wallpaper. The main app reads our window handle from standard output, moves the window
/// behind the icons, and sends "pause", "resume", "mute" or "unmute" on standard input.
/// </summary>
internal sealed class PlayerForm : Form
{
    // Each folder gets its own made-up host name, so wallpapers cannot read each other's storage.
    string localHost = "";
    bool muted = true, paused, failed, reported;
    string? mediaError;
    // A silent video is paused and resumed by the browser itself when hidden and shown. Anything else
    // is put to sleep, and a video with sound does not wake from that, so its page is loaded again.
    readonly bool sleeps, reloads;

    readonly WebView2 view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };

    public PlayerForm(string source, string profile, string? thumbnail, bool media, bool sound, bool scripts, bool internet)
    {
        sleeps = !media || sound;
        reloads = media && sound;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(-32000, -32000, 800, 600);
        BackColor = Color.Black;
        BackgroundImageLayout = ImageLayout.Stretch;
        Controls.Add(view);
        Load += async (_, _) =>
        {
            try
            {
                await Start(source, profile, media, scripts, internet);
                Console.Out.WriteLine($"HWND {Handle.ToInt64()}");
                Console.Out.Flush();
                reported = true;
                _ = ListenAsync();
                if (thumbnail is not null) await SaveThumbnail(thumbnail);
            }
            catch (Exception e)
            {
                Console.Out.WriteLine("ERROR " + e.Message.ReplaceLineEndings(" "));
                Close();
            }
        };
    }

    protected override bool ShowWithoutActivation => true;

    async Task Start(string source, string profile, bool media, bool scripts, bool internet)
    {
        bool local = WallpaperSource.Classify(source) != WallpaperKind.WebUrl;
        // The main app decides when to pause, so the browser must not slow down a page it believes is hidden.
        var arguments = "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion";
        if (local && !media)
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(source))!.ToLowerInvariant();
            localHost = $"w{AppPaths.Key(folder).ToLowerInvariant()}.dynamicwallpaper.example";
            // Scripts could use connections the request filter never sees, so close those too.
            if (scripts && !internet)
            {
                arguments += $" --host-resolver-rules=\"MAP * ~NOTFOUND , EXCLUDE {localHost}\" --force-webrtc-ip-handling-policy=disable_non_proxied_udp";
                profile += "-offline-" + localHost[..17];
            }
        }
        var data = Path.Combine(AppPaths.WebProfilesFolder, profile);
        var options = new CoreWebView2EnvironmentOptions(arguments);
        var environment = await CoreWebView2Environment.CreateAsync(null, data, options);
        await view.EnsureCoreWebView2Async(environment);
        var web = view.CoreWebView2;

        web.Settings.IsScriptEnabled = scripts;
        web.Settings.AreDefaultContextMenusEnabled = false;
        web.Settings.AreDevToolsEnabled = false;
        web.Settings.AreDefaultScriptDialogsEnabled = false;
        web.Settings.IsWebMessageEnabled = false;
        web.Settings.AreHostObjectsAllowed = false;
        web.IsMuted = muted; // until the main app says this monitor should play sound
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        int unresponsive = 0;
        web.ProcessFailed += (_, e) =>
        {
            // After these the main app starts a fresh player. A hung page is reported again and again
            // for as long as it hangs. Other failures recover on their own.
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                or CoreWebView2ProcessFailedKind.RenderProcessExited
                || (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive && ++unresponsive >= 4)) Close();
        };
        var loaded = new TaskCompletionSource();
        web.NavigationCompleted += (_, e) =>
        {
            unresponsive = 0;
            failed = !e.IsSuccess;
            loaded.TrySetResult();
        };

        if (media) await ShowMedia(web, Path.GetFullPath(source), loaded.Task);
        else if (local) await ShowLocalPage(web, Path.GetFullPath(source), internet, loaded.Task);
        else await ShowWebsite(web, new Uri(source).AbsoluteUri, loaded.Task);
    }

    async Task ShowWebsite(CoreWebView2 web, string address, Task loaded)
    {
        RetryWhenOffline(web, address);
        web.Navigate(address);
        await FirstPaint(loaded);
    }

    async Task ShowMedia(CoreWebView2 web, string page, Task loaded)
    {
        // Our own page, which may only show the one file it names.
        web.NavigationStarting += (_, e) =>
        {
            if (!e.Uri.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
        };
        // Without scripts the page cannot say that a video does not play, but the browser can.
        web.GetDevToolsProtocolEventReceiver("Media.playerErrorsRaised").DevToolsProtocolEventReceived += (_, e) =>
        {
            mediaError ??= e.ParameterObjectAsJson.ReplaceLineEndings(" ");
            if (reported) Close();
        };
        await web.CallDevToolsProtocolMethodAsync("Media.enable", "{}");
        web.Navigate(new Uri(page).AbsoluteUri);
        await FirstPaint(loaded);
        await Task.Delay(500); // decoding errors arrive a little after the page has loaded
        if (mediaError is not null) throw new InvalidOperationException("This video cannot be played without mpv: " + mediaError);
    }

    async Task ShowLocalPage(CoreWebView2 web, string file, bool internet, Task loaded)
    {
        web.SetVirtualHostNameToFolderMapping(localHost, Path.GetDirectoryName(file)!, CoreWebView2HostResourceAccessKind.DenyCors);
        web.NavigationStarting += (_, e) =>
        {
            if (!IsLocal(e.Uri) && !internet) e.Cancel = true;
        };
        if (!internet)
        {
            web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            web.WebResourceRequested += (_, e) =>
            {
                if (!IsLocal(e.Request.Uri))
                    e.Response = web.Environment.CreateWebResourceResponse(null, 403, "Blocked", "");
            };
        }
        web.Navigate($"https://{localHost}/{Uri.EscapeDataString(Path.GetFileName(file))}");
        await FirstPaint(loaded);
    }

    // At sign-in the network is often not up yet, and the browser would leave its error page showing.
    void RetryWhenOffline(CoreWebView2 web, string address)
    {
        int failures = 0;
        web.NavigationCompleted += async (_, e) =>
        {
            if (e.IsSuccess) failures = 0;
            if (e.IsSuccess || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
            await Task.Delay(TimeSpan.FromSeconds(failures++ switch { 0 => 5, 1 => 15, _ => 60 }));
            while (paused && !IsDisposed) await Task.Delay(1000);
            if (!IsDisposed) web.Navigate(address);
        };
    }

    // Do not report ready before there is something on screen to freeze.
    static async Task FirstPaint(Task loaded)
    {
        await Task.WhenAny(loaded, Task.Delay(10000));
        await Task.Delay(500);
    }

    // The library shows this for web pages, which Windows cannot make previews of.
    async Task SaveThumbnail(string path)
    {
        if (File.Exists(path)) return;
        await Task.Delay(3000); // by now the window has its real size and the page has settled
        if (paused || failed || IsDisposed) return;
        try
        {
            using var picture = new MemoryStream();
            await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, picture);
            using var full = Image.FromStream(picture);
            using var small = new Bitmap(full, 320, Math.Max(1, 320 * full.Height / full.Width));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            small.Save(path + ".tmp", System.Drawing.Imaging.ImageFormat.Png);
            File.Move(path + ".tmp", path, true); // never leave half a picture behind
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or ArgumentException
            or InvalidOperationException or IOException or UnauthorizedAccessException) { } // only a preview
    }

    bool IsLocal(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var u) && (u.Host == localHost || u.Scheme is "data" or "blob" or "about");

    async Task ListenAsync()
    {
        try
        {
            var input = new StreamReader(Console.OpenStandardInput());
            while (await Task.Run(input.ReadLine) is { } line)
            {
                if (line == "pause") await PauseAsync();
                else if (line == "resume") Resume();
                else if (line is "mute" or "unmute")
                {
                    muted = line == "mute";
                    if (!paused) view.CoreWebView2.IsMuted = muted;
                }
            }
        }
        finally { Close(); } // the main app has gone, or the browser can no longer be controlled
    }

    async Task PauseAsync()
    {
        if (paused) return;
        paused = true;
        view.CoreWebView2.IsMuted = true;
        try
        {
            // Keep a still picture of the page on screen while the browser sleeps.
            var picture = new MemoryStream();
            var capture = view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, picture);
            if (await Task.WhenAny(capture, Task.Delay(3000)) == capture)
            {
                await capture;
                picture.Position = 0;
                BackgroundImage?.Dispose();
                BackgroundImage = Image.FromStream(picture);
            }
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or ArgumentException or InvalidOperationException) { }

        view.Visible = false;
        if (!sleeps) return;
        try { await view.CoreWebView2.TrySuspendAsync(); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
    }

    void Resume()
    {
        if (!paused) return;
        paused = false;
        view.CoreWebView2.Resume();
        view.CoreWebView2.IsMuted = muted;
        if (!reloads)
        {
            ShowView();
            return;
        }
        // The still picture stays up until the page is ready again.
        void Show(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            view.CoreWebView2.NavigationCompleted -= Show;
            if (!paused) ShowView();
        }
        view.CoreWebView2.NavigationCompleted += Show;
        view.CoreWebView2.Reload();
    }

    // The still picture is as large as the screen, so do not keep it while the page plays.
    void ShowView()
    {
        view.Visible = true;
        var still = BackgroundImage;
        BackgroundImage = null;
        still?.Dispose();
    }
}
