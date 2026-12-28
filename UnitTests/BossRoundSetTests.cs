using System;
using System.Globalization;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>A boss's rounds written in code (<see cref="BossRoundSet"/>), read back the way CBC reads the game's JSON</summary>
public class BossRoundSetTests
{
    [Fact]
    public void It_is_read_as_it_was_written()
    {
        var set = new BossRoundSet()
            .AddTo(45).Bloons("Purple", 15)
            .Round(39).Bloons("White", 40, lasts: 12).Bloons("ZebraCamo", 20, start: 6.25, lasts: 8.1);
        Assert.Equal([39, 45], set.Rounds);

        var rounds = ChimpsRoundSet.Parse(set.ToJson());
        Assert.Equal([(39, false), (45, true)], rounds.Select(round => (round.Number, round.AddToRound)));
        Assert.Equal([new("White", 40, 0, 12), new("ZebraCamo", 20, 6.25f, 8.1f)], rounds[0].Groups);
        Assert.Equal([new("Purple", 15, 0, 0)], rounds[1].Groups);
    }

    [Fact]
    public void It_is_the_same_on_a_computer_with_a_decimal_comma()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("nb-NO");
            Assert.Contains("\"start\":1.5,\"duration\":0.0", new BossRoundSet().Round(1).Bloons("Red", start: 1.5).ToJson());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void A_name_with_a_quote_stays_a_name() =>
        Assert.Equal("My \"own\" \\ bloon", ChimpsRoundSet.Parse(new BossRoundSet().Round(1).Bloons("My \"own\" \\ bloon").ToJson())[0].Groups[0].Bloon);

    [Fact]
    public void What_is_wrong_is_said_where_it_is_written()
    {
        var set = new BossRoundSet();
        Assert.Throws<InvalidOperationException>(() => set.Bloons("Red"));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Round(0));
        set.Round(5);
        Assert.Contains("Round 5 has no bloons", Assert.Throws<InvalidOperationException>(() => set.ToJson()).Message);
        Assert.Throws<ArgumentException>(() => set.AddTo(5));
        Assert.Throws<ArgumentException>(() => set.Bloons(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Bloons("Red", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Bloons("Red", start: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Bloons("Red", lasts: double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Bloons("Red", lasts: double.PositiveInfinity));
        Assert.Single(ChimpsRoundSet.Parse(set.Bloons("Red").ToJson()));
    }
}
