using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class CoverageTests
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
}
