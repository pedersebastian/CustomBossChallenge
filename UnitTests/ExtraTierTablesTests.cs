using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>A mod boss's own health and speed for tiers 6 to 10 (#467) are checked as the tables for tiers 1 to 5 are</summary>
public sealed class ExtraTierTablesTests
{
    private static readonly int[] Health = [10, 20, 30, 40, 50];
    private static readonly float[] Speed = [1, 1.1f, 1.2f, 1.3f, 1.4f];

    [Fact]
    public void Tables_left_out_are_fine()
    {
        Assert.Null(CbcApi.ExtraTablesProblem(null, null, null, null));
    }

    [Fact]
    public void Five_good_numbers_in_each_table_are_fine()
    {
        Assert.Null(CbcApi.ExtraTablesProblem(Health, Health, Speed, Speed));
        Assert.Null(CbcApi.ExtraTablesProblem(Health, null, null, Speed));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(0)]
    public void A_table_of_the_wrong_length_is_a_problem_in_each_table(int length)
    {
        var health = new int[length];
        for (var i = 0; i < length; i++) health[i] = 10;
        var speed = new float[length];
        for (var i = 0; i < length; i++) speed[i] = 1;
        Assert.Contains("ExtraTierHealth", CbcApi.ExtraTablesProblem(health, null, null, null));
        Assert.Contains("EliteExtraTierHealth", CbcApi.ExtraTablesProblem(null, health, null, null));
        Assert.Contains("ExtraTierSpeed", CbcApi.ExtraTablesProblem(null, null, speed, null));
        Assert.Contains("EliteExtraTierSpeed", CbcApi.ExtraTablesProblem(null, null, null, speed));
    }

    [Fact]
    public void Health_and_speed_must_be_above_zero()
    {
        Assert.Contains("health", CbcApi.ExtraTablesProblem([1, 2, 0, 4, 5], null, null, null));
        Assert.Contains("health", CbcApi.ExtraTablesProblem(null, [1, 2, -3, 4, 5], null, null));
        Assert.Contains("speed", CbcApi.ExtraTablesProblem(null, null, [1, 1, 0, 1, 1], null));
        Assert.Contains("speed", CbcApi.ExtraTablesProblem(null, null, null, [1, 1, float.NaN, 1, 1]));
        Assert.Contains("speed", CbcApi.ExtraTablesProblem(null, null, [1, 1, float.PositiveInfinity, 1, 1], null));
    }

    [Fact]
    public void Colours_are_five_hex_codes_or_left_out()
    {
        Assert.Null(CbcApi.ExtraColoursProblem(null));
        Assert.Null(CbcApi.ExtraColoursProblem(["#FF8800", "#ff8800", "#000000", "#FFFFFF", "#123abc"]));
        Assert.Contains("each of the 5", CbcApi.ExtraColoursProblem(["#FF8800"]));
        Assert.Contains("each of the 5", CbcApi.ExtraColoursProblem([]));
    }

    [Theory]
    [InlineData("FF8800")]
    [InlineData("#FF880")]
    [InlineData("#FF88000")]
    [InlineData("#GG8800")]
    [InlineData("orange")]
    [InlineData("")]
    [InlineData(null)]
    public void A_colour_that_isnt_one_is_named(string? colour)
    {
        var problem = CbcApi.ExtraColoursProblem(["#FF8800", "#FF8800", colour!, "#FF8800", "#FF8800"]);
        Assert.Contains($"\"{colour}\"", problem);
    }

    [Fact]
    public void There_are_five_extra_tiers()
    {
        Assert.Equal(5, CbcApi.ExtraTiers);
        Assert.Equal(10, CbcApi.Tiers + CbcApi.ExtraTiers);
    }
}
