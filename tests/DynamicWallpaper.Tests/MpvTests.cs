using System.Globalization;
using DynamicWallpaper.Core;
using Xunit;

namespace DynamicWallpaper.Tests;

public class MpvTests
{
    [Fact]
    public void NumbersUseAPlainMinusSignInEveryLanguage()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new("sv-SE");
            Assert.Contains("--brightness=-20", Mpv.Arguments("a.mp4", "p", new LibraryItem { Brightness = -20 }, 0));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void FileNameCannotBecomeAnOption()
    {
        var args = Mpv.Arguments("--script=evil.lua.mp4", "p", new LibraryItem { Speed = 1.5 }, 500).ToList();
        Assert.Equal("--", args[^2]);
        Assert.Contains("--volume=100", args);
        Assert.Contains("--speed=1.5", args);
    }
}
