using System.Linq;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// The random numbers a boss draws from its match's seed (#445): the same after a retry, which a generator of its own
/// would not give
/// </summary>
public class BossRandomTests
{
    private static int[] Draw(int seed, long position, int stream = 0) =>
        Enumerable.Range(0, 5).Select(_ => 0).Zip(Enumerable.Repeat(CbcApi.RandomAt(seed, position, stream), 5), (_, random) => random.Next()).ToArray();

    [Fact]
    public void The_same_seed_position_and_stream_give_the_same_numbers()
    {
        Assert.Equal(Draw(12345, 7, 2), Draw(12345, 7, 2));
    }

    [Fact]
    public void Another_seed_position_or_stream_gives_other_numbers()
    {
        var first = Draw(12345, 7, 2);
        Assert.NotEqual(first, Draw(12346, 7, 2));
        Assert.NotEqual(first, Draw(12345, 8, 2));
        Assert.NotEqual(first, Draw(12345, 7, 3));
    }

    [Fact]
    public void Neighbouring_positions_are_not_alike()
    {
        var firsts = Enumerable.Range(0, 200).Select(position => CbcApi.RandomAt(99, position).Next(1000)).ToList();
        Assert.True(firsts.Distinct().Count() > 150, "positions next to each other should not repeat");
    }

    [Fact]
    public void A_new_seed_is_above_zero_and_a_saved_one_reads_back()
    {
        for (var i = 0; i < 100; i++) Assert.True(CbcApi.NewSeed() > 0);
        Assert.Equal(42, CbcApi.ParseSeed("42"));
        Assert.Null(CbcApi.ParseSeed(null));
        Assert.Null(CbcApi.ParseSeed("-5"));
        Assert.Null(CbcApi.ParseSeed("0"));
        Assert.Null(CbcApi.ParseSeed("abc"));
    }

    [Fact]
    public void Two_bosses_of_a_match_do_not_draw_the_same()
    {
        var seeds = Enumerable.Range(1, 100).Select(match => (One: CbcApi.SeedFor(match, "Alpha"), Two: CbcApi.SeedFor(match, "Beta"))).ToList();
        Assert.All(seeds, pair => Assert.NotEqual(Draw(pair.One, 7), Draw(pair.Two, 7)));
        Assert.All(seeds, pair => Assert.True(pair.One > 0 && pair.Two > 0));
        Assert.Equal(200, seeds.SelectMany(pair => new[] {pair.One, pair.Two}).Distinct().Count());
    }

    [Fact]
    public void The_seed_of_a_boss_is_the_same_in_every_version()
    {
        // A continued game only has the match's seed: with other numbers here it would play on differently after an update
        Assert.Equal((1562354576, 88867), (CbcApi.SeedFor(12345, "MyBoss"), CbcApi.RandomAt(CbcApi.SeedFor(12345, "MyBoss"), 7, 2).Next(1_000_000)));
    }

    [Fact]
    public void The_seed_key_is_not_a_name_a_boss_can_have()
    {
        Assert.NotNull(CbcApi.NameProblem(CbcApi.SeedKey));
    }
}
