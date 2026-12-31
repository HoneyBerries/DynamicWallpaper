using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class SettingsFileTests
{
    [Fact]
    public void SettingsSurviveSaveAndDamage()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var s = new AppSettings();
        s.Add("a.mp4").Volume = 500;
        s.SetWallpaper(AppSettings.AllMonitors, "a.mp4");
        SettingsFile.Save(s, path);
        var loaded = SettingsFile.Load(path);
        Assert.Equal("a.mp4", loaded.SourceFor("anything"));
        Assert.Equal(100, loaded.ItemFor("a.mp4").Volume);
        File.WriteAllText(path, "{ \"Library\": null, \"Pause\": null }");
        Assert.Empty(SettingsFile.Load(path).Library);
        File.WriteAllText(path, "{ not json");
        Assert.Empty(SettingsFile.Load(path).Monitors);
        Assert.True(File.Exists(path + ".bad"));
        File.Delete(path);
        File.Delete(path + ".bad");
    }

    [Fact]
    public void ADamagedFileFallsBackToTheSaveBefore()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        var settings = new AppSettings();
        settings.Add("first.mp4");
        SettingsFile.Save(settings, path);
        settings.Add("second.mp4");
        SettingsFile.Save(settings, path);
        File.WriteAllText(path, new string('\0', 40)); // what a power cut can leave behind

        Assert.Equal("first.mp4", Assert.Single(SettingsFile.Load(path).Library).Source);
        Directory.Delete(folder, true);
    }

    [Fact]
    public void TheFirstSettingsHoldTheSamples()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        Directory.CreateDirectory(Path.Combine(folder, "samples", "Waves"));
        File.WriteAllText(Path.Combine(folder, "samples", "Waves", "Waves.html"), "");
        var path = Path.Combine(folder, "settings.json");

        SettingsFile.CreateIfMissing(path, Path.Combine(folder, "samples"));
        Assert.Equal("Waves", Assert.Single(SettingsFile.Load(path).Library).Name);

        File.WriteAllText(path, "{}");
        SettingsFile.CreateIfMissing(path, Path.Combine(folder, "samples"));
        Assert.Empty(SettingsFile.Load(path).Library);
        Directory.Delete(folder, true);
    }

    [Fact]
    public void TheCopyFromBeforeTheLastSaveStandsInForAMissingFile()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        File.WriteAllText(path + ".bak", """{ "MuteAll": true }""");

        SettingsFile.CreateIfMissing(path, folder);

        Assert.False(File.Exists(path));
        Assert.True(SettingsFile.Load(path).MuteAll);
        Directory.Delete(folder, true);
    }

    [Fact]
    public async Task SavingAndReadingAtTheSameTimeLosesNothing()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "settings.json");
        var settings = new AppSettings { MuteAll = true };
        SettingsFile.Save(settings, path);

        var writers = Enumerable.Range(0, 2).Select(_ => Task.Run(() => { for (int i = 0; i < 50; i++) SettingsFile.Save(settings, path); }));
        var reader = Task.Run(() => { for (int i = 0; i < 100; i++) Assert.True(SettingsFile.Load(path).MuteAll); });
        await Task.WhenAll(writers.Append(reader));
        Directory.Delete(folder, true);
    }

    [Fact]
    public void NightTimesSurviveSaving()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
        SettingsFile.Save(new AppSettings { Night = { Enabled = true, Source = "moon.mp4", From = new(21, 30) } }, path);
        Assert.Equal(new TimeOnly(21, 30), SettingsFile.Load(path).Night.From);
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }

    [Fact]
    public void AnUpdateChangesWhatIsOnDisk()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "settings.json");
        SettingsFile.Save(new AppSettings { MuteAll = true }, path);

        SettingsFile.Update(path, s => s.SetWallpaper(AppSettings.AllMonitors, "a.mp4"));

        var loaded = SettingsFile.Load(path);
        Assert.True(loaded.MuteAll);
        Assert.Equal("a.mp4", loaded.SourceFor("one"));
        Directory.Delete(Path.GetDirectoryName(path)!, true);
    }
}
