using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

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
