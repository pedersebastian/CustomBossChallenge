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
}
