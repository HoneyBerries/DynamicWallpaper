using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class NightTests
{
    static AppSettings Settings()
    {
        var settings = new AppSettings { Night = { Enabled = true, Source = "moon.mp4" } };
        settings.SetWallpaper(AppSettings.AllMonitors, "sun.mp4", new TimeOnly(12, 0));
        return settings;
    }

    [Theory]
    [InlineData(18, false)]
    [InlineData(19, true)]
    [InlineData(2, true)]
    [InlineData(7, false)]
    public void TheNightRunsPastMidnight(int hour, bool night) => Assert.Equal(night, Settings().Night.IsNow(new TimeOnly(hour, 0)));

    [Fact]
    public void TheNightWallpaperGivesWayOnlyToAMonitorsOwnChoice()
    {
        var settings = Settings();
        settings.SetWallpaper("two", "own.mp4");
        Assert.Equal("moon.mp4", settings.SourceFor("one", "list.mp4", night: true));
        Assert.Equal("own.mp4", settings.SourceFor("two", night: true));
        Assert.Equal("sun.mp4", settings.SourceFor("one"));
    }

    [Fact]
    public void ChoosingAtNightTurnsTheNightWallpaperOff()
    {
        var settings = Settings();
        settings.SetWallpaper(AppSettings.AllMonitors, "other.mp4", new TimeOnly(23, 0));
        Assert.False(settings.Night.Enabled);
    }
}
