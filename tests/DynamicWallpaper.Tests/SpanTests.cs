using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class SpanTests
{
    [Fact]
    public void TheSpanCoversEveryMonitor() =>
        Assert.Equal(new RectI(-1280, 0, 1920, 1200), new RectI(0, 0, 1920, 1080).Union(new RectI(-1280, 200, 0, 1200)));

    [Fact]
    public void TheSpanShowsTheChoiceForAllMonitors()
    {
        var settings = new AppSettings();
        settings.SetWallpaper(AppSettings.AllMonitors, "a.mp4");
        settings.SetWallpaper("one", "b.mp4");
        Assert.Equal("a.mp4", settings.SourceFor(AppSettings.SpanMonitor));
    }
}
