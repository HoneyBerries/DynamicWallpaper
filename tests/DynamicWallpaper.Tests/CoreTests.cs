using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class CoreTests
{
    static readonly RectI Screen = new(0, 0, 1000, 1000);

    [Fact] public void NothingOpenCoversNothing() => Assert.Equal(0, Coverage.CoveredFraction(Screen, []));

    [Fact]
    public void TwoSideBySideWindowsCoverEverything() =>
        Assert.Equal(1, Coverage.CoveredFraction(Screen, [new(0, 0, 500, 1000), new(500, 0, 1000, 1000)]));

    [Fact]
    public void OverlapIsNotCountedTwice() =>
        Assert.Equal(0.5, Coverage.CoveredFraction(Screen, [new(0, 0, 500, 1000), new(0, 0, 500, 1000)]));

    [Fact]
    public void WindowsOnAnotherMonitorAreIgnored() =>
        Assert.Equal(0, Coverage.CoveredFraction(Screen, [new(-1920, 0, 0, 1080)]));

    [Theory]
    [InlineData(@"C:\a\b.MP4", WallpaperKind.Video)]
    [InlineData(@"C:\a\index.html", WallpaperKind.WebPage)]
    [InlineData("https://example.com/x.mp4", WallpaperKind.WebUrl)]
    [InlineData(@"C:\a\tool.exe", WallpaperKind.Unknown)]
    [InlineData("", WallpaperKind.Unknown)]
    public void SourcesAreClassified(string source, WallpaperKind kind) =>
        Assert.Equal(kind, WallpaperSource.Classify(source));

    [Fact]
    public void PausingFollowsSettings()
    {
        var s = new AppSettings();
        var idle = new PauseInputs(false, false, false, false, 0);
        Assert.False(PausePolicy.ShouldPause(idle, s));
        Assert.True(PausePolicy.ShouldPause(idle with { CoveredFraction = 0.96 }, s));
        Assert.True(PausePolicy.ShouldPause(idle with { SessionLocked = true }, s));
        s.PauseWhenCovered = false;
        s.PauseOnBattery = false;
        Assert.False(PausePolicy.ShouldPause(idle with { CoveredFraction = 1, OnBattery = true, FullScreenApp = true }, s));
    }

    [Fact]
    public void SettingsSurviveSaveAndDamage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var s = new AppSettings();
        s.Monitors[AppSettings.AllMonitors] = new() { Source = "a.mp4", Volume = 30 };
        s.Save(path);
        Assert.Equal("a.mp4", AppSettings.Load(path).For("anything")!.Source);
        File.WriteAllText(path, "{ not json");
        Assert.Empty(AppSettings.Load(path).Monitors);
        Assert.True(File.Exists(path + ".bad"));
        File.Delete(path);
        File.Delete(path + ".bad");
    }

    [Fact]
    public void WebPagesNeedTheirOwnFolder()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.False(WallpaperSource.HasOwnFolder(Path.Combine(Path.GetPathRoot(profile)!, "a.html")));
        Assert.False(WallpaperSource.HasOwnFolder(Path.Combine(profile, "a.html")));
        Assert.False(WallpaperSource.HasOwnFolder(Path.Combine(Path.GetDirectoryName(profile) is { } up && up != Path.GetPathRoot(profile) ? up : profile, "a.html")));
        Assert.True(WallpaperSource.HasOwnFolder(Path.Combine(profile, "walls", "rain", "a.html")));
    }

    [Fact]
    public void MpvFileNameCannotBecomeAnOption()
    {
        var args = Mpv.Arguments("--script=evil.lua.mp4", "p", 500, false).ToList();
        Assert.Equal("--", args[^2]);
        Assert.Contains("--volume=100", args);
    }
}
