using Xunit;

namespace MouseKeyb.Tests;

/// <summary>
/// Unit tests for 4-direction gesture pattern validation and enhanced key token parsing.
/// </summary>
public class PatternValidationTests
{
    [Theory]
    [InlineData("D", true)]
    [InlineData("udlr", true)]
    [InlineData("DRU", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("NE", false)]
    [InlineData("D1", false)]
    public void IsValidPattern_ShouldAllowOnlyFourDirectionTokens(string pattern, bool expected)
    {
        Assert.Equal(expected, GestureRecognizer.IsValidPattern(pattern));
    }

    [Fact]
    public void ParseKeysString_ShouldSupportRWinExtendedFunctionKeysMediaAndDelay()
    {
        var strokes = GestureMapping.ParseKeysString("<Win>+F15+Delay(150)+VolumeUp");

        Assert.Equal(5, strokes.Count);
        Assert.Equal((ushort)0x5B, strokes[0].Vk);
        Assert.Equal(KeyEventType.Down, strokes[0].Type);
        Assert.Equal((ushort)0x7E, strokes[1].Vk); // F15 = 0x6F + 15 = 0x7E
        Assert.Equal((ushort)0x5B, strokes[2].Vk);
        Assert.Equal(KeyEventType.Up, strokes[2].Type);
        Assert.Equal(150, strokes[3].DelayMs);
        Assert.Equal((ushort)0xAF, strokes[4].Vk); // VolumeUp
    }

    [Fact]
    public void ParseKeysString_ShouldDistinguishLWinAndRWin()
    {
        var lwin = GestureMapping.ParseKeysString("LWin");
        var rwin = GestureMapping.ParseKeysString("RWin");

        Assert.Equal(2, lwin.Count);
        Assert.Equal(2, rwin.Count);
        Assert.Equal((ushort)0x5B, lwin[0].Vk);
        Assert.Equal((ushort)0x5C, rwin[0].Vk);
    }
}
