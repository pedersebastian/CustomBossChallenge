using System.Linq;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>Which skulls a boss's health went past between two frames (#440)</summary>
public class SkullCrossedTests
{
    private static readonly float[] Skulls = [0.75f, 0.5f, 0.25f];

    [Fact]
    public void Nothing_is_passed_while_the_health_stays_above_the_next_skull()
    {
        Assert.Empty(SkullMath.Crossed(Skulls, 1f, 0.8f));
    }

    [Fact]
    public void A_skull_is_passed_when_the_share_reaches_it()
    {
        Assert.Equal([1], SkullMath.Crossed(Skulls, 0.8f, 0.75f));
        Assert.Equal([2], SkullMath.Crossed(Skulls, 0.6f, 0.4f));
    }

    [Fact]
    public void A_big_hit_passes_each_skull_in_the_order_they_come()
    {
        Assert.Equal([1, 2, 3], SkullMath.Crossed(Skulls, 1f, 0.1f));
        Assert.Equal([2, 3], SkullMath.Crossed(Skulls, 0.6f, 0f));
    }

    [Fact]
    public void A_skull_already_passed_is_not_passed_again()
    {
        Assert.Empty(SkullMath.Crossed(Skulls, 0.7f, 0.6f));
        Assert.Empty(SkullMath.Crossed(Skulls, 0.5f, 0.5f));
        // It was passed in the frame that brought the health to exactly 50 %
        Assert.Empty(SkullMath.Crossed(Skulls, 0.5f, 0.4f));
    }

    [Fact]
    public void Healing_passes_nothing()
    {
        Assert.Empty(SkullMath.Crossed(Skulls, 0.4f, 0.9f));
    }

    [Fact]
    public void Skulls_in_any_order_count_from_the_highest()
    {
        Assert.Equal([1], SkullMath.Crossed(new[] {0.25f, 0.75f, 0.5f}, 0.9f, 0.7f));
    }

    [Fact]
    public void A_boss_without_skulls_passes_none()
    {
        Assert.Empty(SkullMath.Crossed(null, 1f, 0f));
        Assert.Empty(SkullMath.Crossed(System.Array.Empty<float>(), 1f, 0f));
    }

    /// <summary>The game stops the boss at 65,767 of 305,893, a hair above 21.5% when it is divided again</summary>
    [Fact]
    public void A_boss_that_stops_right_at_a_skull_has_passed_it()
    {
        Assert.True(65767f / 305893f > 0.215f);
        Assert.Equal([1], SkullMath.CrossedHealth([0.215f], 305893, 100000, 65767));
        Assert.Empty(SkullMath.CrossedHealth([0.215f], 305893, 100000, 65768));
        Assert.Empty(SkullMath.CrossedHealth([0.215f], 305893, 65767, 60000));
    }

    [Fact]
    public void Every_percentage_is_passed_where_the_game_stops_the_boss()
    {
        for (var percent = 1; percent < 100; percent++)
        {
            for (var max = 1000; max < 5_000_000; max += 997)
            {
                var share = percent / 100f;
                var stop = (int) (share * max);
                if (!SkullMath.CrossedHealth([share], max, max, stop).SequenceEqual([1]))
                    Assert.Fail($"{percent}% of {max}: the boss stops at {stop}");
            }
        }
    }
}
