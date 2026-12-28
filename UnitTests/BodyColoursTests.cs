using System.Linq;
using Xunit;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;

namespace CustomBossChallenge.UnitTests;

/// <summary>The colours a boss gives its host's body</summary>
public class BodyColoursTests
{
    private static string At(byte[] ramp, int light) => $"{ramp[light * 3]:X2}{ramp[light * 3 + 1]:X2}{ramp[light * 3 + 2]:X2}";

    [Fact]
    public void The_colours_are_spread_from_dark_to_light()
    {
        var ramp = BodyColours.Ramp([TierColor.FromHex("#000000"), TierColor.FromHex("#FF0000"), TierColor.FromHex("#FFFFFF")]);
        Assert.Equal(256 * 3, ramp.Length);
        Assert.Equal("000000", At(ramp, 0));
        Assert.Equal("400000", At(ramp, 32));
        Assert.Equal("FE0000", At(ramp, 127));
        Assert.Equal("FF0101", At(ramp, 128));
        Assert.Equal("FFFFFF", At(ramp, 255));
    }

    [Fact]
    public void Two_are_enough_and_the_last_may_be_the_darkest()
    {
        var ramp = BodyColours.Ramp([TierColor.FromHex("#FFFFFF"), TierColor.FromHex("#000000")]);
        Assert.Equal("FFFFFF", At(ramp, 0));
        Assert.Equal("7F7F7F", At(ramp, 128));
        Assert.Equal("000000", At(ramp, 255));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(255, 255, 255, 255)]
    [InlineData(255, 0, 0, 76)]
    [InlineData(0, 255, 0, 150)]
    [InlineData(0, 0, 255, 27)]
    public void Green_is_lighter_than_red_and_blue_is_the_darkest(byte red, byte green, byte blue, int light) =>
        Assert.Equal(light, BodyColours.Lightness(red, green, blue));

    [Fact]
    public void Normal_and_elite_have_their_own_until_they_are_taken_away()
    {
        try
        {
            BodyColours.Set("BodyTest", false, ["#000000", "#FFFFFF"]);
            Assert.NotNull(BodyColours.Of("BodyTest", false));
            Assert.Null(BodyColours.Of("BodyTest", true));
        }
        finally
        {
            BodyColours.Set("BodyTest", false, null);
        }

        Assert.Null(BodyColours.Of("BodyTest", false));
    }

    [Fact]
    public void It_takes_two_to_eight_hex_codes()
    {
        Assert.Null(CbcApi.BodyColoursProblem(null));
        Assert.Null(CbcApi.BodyColoursProblem(["#1A0B2E", "#f3e8ff"]));
        Assert.Null(CbcApi.BodyColoursProblem(Enumerable.Repeat("#1A0B2E", 8).ToArray()));
        Assert.Contains("2 to 8", CbcApi.BodyColoursProblem([]));
        Assert.Contains("2 to 8", CbcApi.BodyColoursProblem(["#1A0B2E"]));
        Assert.Contains("2 to 8", CbcApi.BodyColoursProblem(Enumerable.Repeat("#1A0B2E", 9).ToArray()));
        Assert.Contains("BodyColours has \"purple\"", CbcApi.BodyColoursProblem(["#1A0B2E", "purple"]));
        Assert.Contains("BodyColours has \"\"", CbcApi.BodyColoursProblem(["#1A0B2E", null!]));
    }
}
