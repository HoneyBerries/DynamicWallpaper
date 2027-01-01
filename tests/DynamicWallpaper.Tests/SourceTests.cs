using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class SourceTests
{
    [Theory]
    [InlineData(@"C:\a\b.MP4", WallpaperKind.Video)]
    [InlineData(@"C:\a\index.html", WallpaperKind.WebPage)]
    [InlineData("https://example.com/x.mp4", WallpaperKind.WebUrl)]
    [InlineData(@"C:\a\tool.exe", WallpaperKind.Unknown)]
    [InlineData("", WallpaperKind.Unknown)]
    public void SourcesAreClassified(string source, WallpaperKind kind) =>
        Assert.Equal(kind, WallpaperSource.Classify(source));

    [Fact]
    public void WebPagesNeedTheirOwnFolder()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(WallpaperSource.HasOwnFolder(Path.Combine(Path.GetPathRoot(profile)!, "a.html")));
        Assert.False(WallpaperSource.HasOwnFolder(Path.Combine(profile, "a.html")));
        Assert.True(WallpaperSource.HasOwnFolder(Path.Combine(profile, "walls", "rain", "a.html")));
    }

    [Fact]
    public void AWallpaperThatCannotBeShownSaysWhy()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var video = Path.Combine(folder, "clip.mkv");
        File.WriteAllText(video, "");

        Assert.Null(WallpaperSource.Problem(video, mpv: true));
        Assert.Contains("needs mpv", WallpaperSource.Problem(video, mpv: false));
        Assert.Contains("File not found", WallpaperSource.Problem(Path.Combine(folder, "gone.mp4"), mpv: true));
        Assert.Contains("Unsupported", WallpaperSource.Problem("notes.txt", mpv: true));
        Assert.Null(WallpaperSource.Problem("https://example.com", mpv: false));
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
