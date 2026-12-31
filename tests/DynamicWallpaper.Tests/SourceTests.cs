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
}
