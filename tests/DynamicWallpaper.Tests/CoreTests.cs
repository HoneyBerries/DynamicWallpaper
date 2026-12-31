using System.Globalization;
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

public class PauseTests
{
    [Fact]
    public void PausingFollowsSettings()
    {
        var p = new PauseSettings();
        Assert.Null(PausePolicy.Reason(new(), p));
        Assert.NotNull(PausePolicy.Reason(new(CoveredFraction: 0.96), p));
        Assert.NotNull(PausePolicy.Reason(new(SessionLocked: true), p));
        Assert.NotNull(PausePolicy.Reason(new(RemoteDesktop: true), p));
        p.WhenCovered = p.OnBattery = p.OnFullScreen = false;
        Assert.Null(PausePolicy.Reason(new(CoveredFraction: 1, OnBattery: true, FullScreenApp: true), p));
    }

    [Fact]
    public void AppRulesMatchRunningOrFocusedPrograms()
    {
        var running = new HashSet<string>(["Game"], StringComparer.OrdinalIgnoreCase);
        Assert.True(AppRules.Matches([new() { Process = @"C:\x\game.EXE" }], running, ""));
        Assert.False(AppRules.Matches([new() { Process = "game", OnlyWhenFocused = true }], running, "explorer"));
        Assert.True(AppRules.Matches([new() { Process = "game.exe", OnlyWhenFocused = true }], running, "Game"));
    }
}

public class PlaylistTests
{
    static readonly string[] Items = ["a", "b", "c"];

    [Fact]
    public void PlaysInOrderAndWraps()
    {
        Assert.Equal("a", PlaylistRotation.Next(Items, null, false, new Random(1)));
        Assert.Equal("a", PlaylistRotation.Next(Items, "c", false, new Random(1)));
        Assert.Null(PlaylistRotation.Next([], "a", false, new Random(1)));
    }

    [Fact]
    public void ShuffleNeverRepeatsImmediately()
    {
        var random = new Random(7);
        for (int i = 0; i < 200; i++) Assert.NotEqual("b", PlaylistRotation.Next(Items, "b", true, random));
    }
}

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
    public void SettingsSurviveSaveAndDamage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var s = new AppSettings();
        s.Add("a.mp4").Volume = 500;
        s.SetWallpaper(AppSettings.AllMonitors, "a.mp4");
        s.Save(path);
        var loaded = AppSettings.Load(path);
        Assert.Equal("a.mp4", loaded.SourceFor("anything"));
        Assert.Equal(100, loaded.ItemFor("a.mp4").Volume);
        File.WriteAllText(path, "{ \"Library\": null, \"Pause\": null }");
        Assert.Empty(AppSettings.Load(path).Library);
        File.WriteAllText(path, "{ not json");
        Assert.Empty(AppSettings.Load(path).Monitors);
        Assert.True(File.Exists(path + ".bad"));
        File.Delete(path);
        File.Delete(path + ".bad");
    }
}

public class MpvTests
{
    [Fact]
    public void NumbersUseAPlainMinusSignInEveryLanguage()
    {
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("sv-SE");
            Assert.Contains("--brightness=-20", Mpv.Arguments("a.mp4", "p", new LibraryItem { Brightness = -20 }, 0, false));
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void FileNameCannotBecomeAnOption()
    {
        var args = Mpv.Arguments("--script=evil.lua.mp4", "p", new LibraryItem { Speed = 1.5 }, 500, false).ToList();
        Assert.Equal("--", args[^2]);
        Assert.Contains("--volume=100", args);
        Assert.Contains("--speed=1.5", args);
    }
}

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

public class RobustnessTests
{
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

    [Fact]
    public void ADamagedFileFallsBackToTheSaveBefore()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        var settings = new AppSettings();
        settings.Add("first.mp4");
        settings.Save(path);
        settings.Add("second.mp4");
        settings.Save(path);
        File.WriteAllText(path, new string('\0', 40)); // what a power cut can leave behind

        Assert.Equal("first.mp4", Assert.Single(AppSettings.Load(path).Library).Source);
        Directory.Delete(folder, true);
    }
}

public class CommandTests
{
    [Fact]
    public void CommandsAreRead()
    {
        Assert.Null(AppCommand.Parse(["--background"]));
        Assert.Null(AppCommand.Parse(["--set"]));
        Assert.Equal(new AppCommand(CommandKind.TogglePause), AppCommand.Parse(["--toggle"]));
        var set = AppCommand.Parse(["--monitor", "2", "--set", "clip.mp4"]);
        Assert.Equal(new AppCommand(CommandKind.Set, Path.GetFullPath("clip.mp4"), 2), set);
        Assert.Equal("https://example.com", AppCommand.Parse(["--set", "https://example.com"])!.Source);
    }

    [Fact]
    public void TheFirstSettingsHoldTheSamples()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        Directory.CreateDirectory(Path.Combine(folder, "samples", "Waves"));
        File.WriteAllText(Path.Combine(folder, "samples", "Waves", "Waves.html"), "");
        var path = Path.Combine(folder, "settings.json");

        AppSettings.CreateIfMissing(path, Path.Combine(folder, "samples"));
        Assert.Equal("Waves", Assert.Single(AppSettings.Load(path).Library).Name);

        File.WriteAllText(path, "{}");
        AppSettings.CreateIfMissing(path, Path.Combine(folder, "samples"));
        Assert.Empty(AppSettings.Load(path).Library);
        Directory.Delete(folder, true);
    }
}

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

public class SharedFileTests
{
    [Fact]
    public void TheCopyFromBeforeTheLastSaveStandsInForAMissingFile()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        File.WriteAllText(path + ".bak", """{ "MuteAll": true }""");

        AppSettings.CreateIfMissing(path, folder);

        Assert.False(File.Exists(path));
        Assert.True(AppSettings.Load(path).MuteAll);
        Directory.Delete(folder, true);
    }

    [Fact]
    public async Task SavingAndReadingAtTheSameTimeLosesNothing()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        var settings = new AppSettings { MuteAll = true };
        settings.Save(path);

        var writers = Enumerable.Range(0, 2).Select(_ => Task.Run(() => { for (int i = 0; i < 50; i++) settings.Save(path); }));
        var reader = Task.Run(() => { for (int i = 0; i < 100; i++) Assert.True(AppSettings.Load(path).MuteAll); });
        await Task.WhenAll(writers.Append(reader));
        Directory.Delete(folder, true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void SettingNothingIsNotACommand(string source) => Assert.Null(AppCommand.Parse(["--set", source]));
}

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

    [Fact]
    public void NightTimesSurviveSaving()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
        new AppSettings { Night = { Enabled = true, Source = "moon.mp4", From = new(21, 30) } }.Save(path);
        Assert.Equal(new TimeOnly(21, 30), AppSettings.Load(path).Night.From);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}

public class UpdateTests
{
    [Fact]
    public void AnUpdateChangesWhatIsOnDisk()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
        new AppSettings { MuteAll = true }.Save(path);

        AppSettings.Update(path, s => s.SetWallpaper(AppSettings.AllMonitors, "a.mp4"));

        var loaded = AppSettings.Load(path);
        Assert.True(loaded.MuteAll);
        Assert.Equal("a.mp4", loaded.SourceFor("one"));
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}
