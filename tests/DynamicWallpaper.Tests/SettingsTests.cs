using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class SettingsTests
{
    [Fact]
    public void MonitorChoiceBeatsPlaylistWhichBeatsAll()
    {
        var s = new AppSettings();
        s.SetWallpaper(AppSettings.AllMonitors, "all.mp4");
        s.Playlist.Enabled = true;
        Assert.Equal("list.mp4", s.SourceFor("one", "list.mp4"));
        s.SetWallpaper("one", "own.mp4");
        Assert.Equal("own.mp4", s.SourceFor("one", "list.mp4"));
        s.SetWallpaper(AppSettings.AllMonitors, "new.mp4");
        Assert.Equal("new.mp4", s.SourceFor("one", "list.mp4"));
    }

    [Fact]
    public void RemovingFromLibraryRemovesItEverywhere()
    {
        var s = new AppSettings();
        s.Add("a.mp4");
        s.Add("A.MP4");
        Assert.Single(s.Library);
        s.SetWallpaper("one", "a.mp4");
        s.Playlist.Items.Add("a.mp4");
        s.Remove("a.mp4");
        Assert.Empty(s.Library);
        Assert.Empty(s.Monitors);
        Assert.Empty(s.Playlist.Items);
    }

    [Fact]
    public void AMonitorCanBeToldToShowNothing()
    {
        var settings = new AppSettings();
        settings.SetWallpaper(AppSettings.AllMonitors, "a.mp4");
        settings.SetWallpaper("two", "");
        settings.Normalize();
        Assert.Null(settings.SourceFor("two", "playlist.mp4"));
        Assert.Equal("a.mp4", settings.SourceFor("one"));
    }
}
