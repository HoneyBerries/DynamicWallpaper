using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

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
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void SettingNothingIsNotACommand(string source) => Assert.Null(AppCommand.Parse(["--set", source]));
}
