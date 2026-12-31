using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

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
