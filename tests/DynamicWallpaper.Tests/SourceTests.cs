using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class SourceTests
{
    [Theory]
    [InlineData(@"C:\a\b.MP4", true)]
    [InlineData(@"C:\a\b.webp", true)]
    [InlineData(@"C:\a\index.html", false)]
    [InlineData("https://example.com", false)]
    [InlineData("", false)]
    public void OnlyVideosAndPicturesAreSupported(string source, bool supported) =>
        Assert.Equal(supported, WallpaperSource.IsSupported(source));

    [Fact]
    public void AWallpaperThatCannotBeShownSaysWhy()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var video = Path.Combine(folder, "clip.mkv");
        File.WriteAllText(video, "");

        Assert.Null(WallpaperSource.Problem(video, hasMpv: true));
        Assert.Contains("mpv, is missing", WallpaperSource.Problem(video, hasMpv: false));
        Assert.Contains("File not found", WallpaperSource.Problem(Path.Combine(folder, "gone.mp4"), hasMpv: true));
        Assert.Contains("Unsupported", WallpaperSource.Problem("notes.txt", hasMpv: true));
        Directory.Delete(folder, true);
    }

    [Fact]
    public void TheRuleNamesWhatDecides()
    {
        var s = new AppSettings { Playlist = { Enabled = true } };
        s.Monitors["one"] = "a.mp4";

        Assert.Equal(WallpaperRule.Own, s.RuleFor("one", night: true));
        Assert.Equal(WallpaperRule.Night, s.RuleFor("two", night: true));
        Assert.Equal(WallpaperRule.Playlist, s.RuleFor("two", night: false));
        s.Playlist.Enabled = false;
        Assert.Equal(WallpaperRule.AllMonitors, s.RuleFor(AppSettings.AllMonitors, night: false));
    }
}
