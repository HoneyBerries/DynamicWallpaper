using System.Globalization;
using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class MediaPageTests
{
    [Theory]
    [InlineData(@"C:\Videos\a b#1 100%.mp4", "file:///C:/Videos/a%20b%231%20100%25.mp4")]
    [InlineData(@"\\server\share\a.mp4", "file://server/share/a.mp4")]
    [InlineData(@"C:\x\it's ""q"".mp4", "file:///C:/x/it%27s%20%22q%22.mp4")]
    public void FileNamesAreEscaped(string path, string url) => Assert.Equal(url, MediaPage.FileUrl(path));

    [Fact]
    public void PageSuitsTheFileAndItsOptions()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var video = MediaPage.Build(@"C:\v\a.mp4", new LibraryItem { Brightness = 25, Fit = FitMode.Fit }, silent: true);
            Assert.Contains(" muted>", video);
            Assert.DoesNotContain(" muted>", MediaPage.Build(@"C:\v\a.mp4", new LibraryItem(), silent: false));
            Assert.Contains("<video", video);
            Assert.Contains("brightness(1.25) contrast(1) saturate(1)", video);
            Assert.Contains("object-fit: contain", video);
            var picture = MediaPage.Build(@"C:\v\a.gif", new LibraryItem(), silent: true);
            Assert.Contains("<img", picture);
            Assert.Contains("filter: none", picture);
            Assert.DoesNotContain("<script", video + picture);
        }
        finally { CultureInfo.CurrentCulture = culture; }
    }

    [Fact]
    public void OnlyFormatsABrowserPlaysAreShown()
    {
        Assert.True(MediaPage.CanShow("a.MP4"));
        Assert.False(MediaPage.CanShow("a.avi"));
    }
}
