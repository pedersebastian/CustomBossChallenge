using System;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The boss API's small helpers that need nothing of the game</summary>
public class ApiHelpersTests
{
    [Theory]
    [InlineData(1, 10)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    [InlineData(10, 30)]
    [InlineData(0, 10)]
    public void A_tier_past_the_table_gets_its_last_entry(int tier, int expected)
    {
        Assert.Equal(expected, CbcApi.ForTier([10, 20, 30], tier));
    }

    [Fact]
    public void An_empty_table_says_so() => Assert.Throws<ArgumentException>(() => CbcApi.ForTier(Array.Empty<int>(), 1));

    private static readonly string[] Files =
        ["MyBossMod.Rounds.rounds.json", "MyBossMod.Rounds.other-rounds.json", "MyBossMod.A.body.gz", "MyBossMod.B.body.gz", "plain.txt"];

    [Theory]
    [InlineData("rounds.json", "MyBossMod.Rounds.rounds.json")]
    [InlineData("Rounds/rounds.json", "MyBossMod.Rounds.rounds.json")]
    [InlineData("Rounds\\ROUNDS.json", "MyBossMod.Rounds.rounds.json")]
    [InlineData("MyBossMod.Rounds.rounds.json", "MyBossMod.Rounds.rounds.json")]
    [InlineData("plain.txt", "plain.txt")]
    [InlineData("B/body.gz", "MyBossMod.B.body.gz")]
    // Not a part of another file's name, not one of two, not nothing
    [InlineData("unds.json", null)]
    [InlineData("body.gz", null)]
    [InlineData("missing.json", null)]
    [InlineData("", null)]
    public void A_built_in_file_is_found_by_the_end_of_its_name(string file, string? expected)
    {
        Assert.Equal(expected, EmbeddedFile.Find(Files, file));
    }

    [Fact]
    public void An_effect_says_until_when_for_the_one_that_holds_it_longest()
    {
        var effects = new TimedEffects<string>();
        Assert.Null(effects.Until("t", 0));
        effects.Apply("t", 0, 100, owner: 1);
        effects.Apply("t", 0, 300, owner: 2);
        Assert.Equal(300, effects.Until("t", 0));
        effects.End("t", 0, owner: 2);
        Assert.Equal(100, effects.Until("t", 0));
    }
}
