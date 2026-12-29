using System;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>How fast a boss loses health and how long it lasts (#86)</summary>
public class BossPaceTests
{
    private const int Second = 60;

    /// <summary>Plays <paramref name="seconds"/> in which the boss loses the same every frame</summary>
    private static (long Frame, double Health) Play(BossPace pace, long frame, double health, double seconds, double perSecond,
        int step = 1, int tier = 1, double max = 100_000)
    {
        for (var played = 0; played < seconds * Second; played += step)
        {
            pace.Record(frame, tier, health, max);
            frame += step;
            health -= perSecond / Second * step;
        }
        pace.Record(frame, tier, health, max);
        return (frame, health);
    }

    [Fact]
    public void Nothing_is_shown_before_the_first_hit()
    {
        var pace = new BossPace();
        Play(pace, 0, 100_000, 5, 0);
        Assert.Null(pace.DamagePerSecond);
        Assert.Null(pace.TimeLeft);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)] // Fast forward: fewer looks for the same time of the game
    public void A_steady_pace_is_the_pace_and_the_health_left_divided_by_it(int step)
    {
        var pace = new BossPace();
        // The seconds before the first hit, when it can't be hurt, don't count
        var (frame, health) = Play(pace, 0, 100_000, 5, 0, step);
        (_, health) = Play(pace, frame, health, 4, 1000, step);
        Assert.Equal(1000, pace.DamagePerSecond!.Value, 0);
        Assert.Equal(health / 1000, pace.TimeLeft!.Value.TotalSeconds, 1);
    }

    [Fact]
    public void Only_the_last_seconds_count()
    {
        var pace = new BossPace();
        var (frame, health) = Play(pace, 0, 100_000, 20, 1000);
        Play(pace, frame, health, BossPace.WindowSeconds, 200);
        Assert.Equal(200, pace.DamagePerSecond!.Value, 0);
    }

    [Fact]
    public void A_boss_nothing_hits_any_more_has_no_time_left_to_show()
    {
        var pace = new BossPace();
        var (frame, health) = Play(pace, 0, 100_000, 5, 1000);
        Play(pace, frame, health, BossPace.WindowSeconds + 1, 0);
        Assert.Equal(0, pace.DamagePerSecond);
        Assert.Null(pace.TimeLeft);
    }

    [Fact]
    public void After_a_long_time_without_a_hit_the_pace_is_that_of_the_new_hits()
    {
        var pace = new BossPace();
        var (frame, health) = Play(pace, 0, 100_000, 5, 1000);
        (frame, health) = Play(pace, frame, health, BossPace.WindowSeconds + 5, 0);
        (_, health) = Play(pace, frame, health, 2, 1000);
        Assert.Equal(1000, pace.DamagePerSecond!.Value, 0);
        Assert.Equal(health / 1000, pace.TimeLeft!.Value.TotalSeconds, 1);
    }

    [Fact]
    public void Healing_is_no_negative_pace_but_makes_it_take_longer()
    {
        var pace = new BossPace();
        var (frame, health) = Play(pace, 0, 100_000, 10, 1000);
        pace.Record(frame + 1, 1, health + 5000, 100_000);
        Assert.InRange(pace.DamagePerSecond!.Value, 995, 1000);
        Assert.InRange(pace.TimeLeft!.Value.TotalSeconds, (health + 5000) / 500, (health + 5000) / 495);

        pace.Record(frame + 2, 1, health + 50_000, 100_000);
        Assert.True(pace.DamagePerSecond > 0);
        Assert.Null(pace.TimeLeft);
    }

    [Fact]
    public void One_big_hit_is_averaged_over_a_second_at_least()
    {
        var pace = new BossPace();
        pace.Record(0, 1, 1000, 1000);
        pace.Record(1, 1, 500, 1000);
        Assert.Equal(500, pace.DamagePerSecond);
        Assert.Equal(TimeSpan.FromSeconds(1), pace.TimeLeft);
    }

    [Fact]
    public void Another_tier_a_retry_and_a_new_most_health_start_over()
    {
        foreach (var (frame, tier, max) in new[] {(700L, 2, 100_000d), (10L, 1, 100_000d), (700L, 1, 50_000d)})
        {
            var pace = new BossPace();
            Play(pace, 0, 100_000, 10, 1000);
            pace.Record(frame, tier, 40_000, max);
            Assert.Null(pace.DamagePerSecond);
        }
    }

    [Fact]
    public void A_pace_that_takes_hours_shows_no_time()
    {
        var pace = new BossPace();
        Play(pace, 0, 2_000_000_000, 10, 60, max: 2_000_000_000);
        Assert.Equal(60, pace.DamagePerSecond!.Value, 0);
        Assert.Null(pace.TimeLeft);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(949.6, "950")]
    [InlineData(999.4, "999")]
    [InlineData(999.6, "1.00K")]
    [InlineData(1234, "1.23K")]
    [InlineData(9996, "10.0K")]
    [InlineData(12_345, "12.3K")]
    [InlineData(123_456, "123K")]
    [InlineData(999_600, "1.00M")]
    [InlineData(4_560_000, "4.56M")]
    [InlineData(2_147_000_000, "2.15B")]
    [InlineData(999_600_000_000, "1.00T")]
    [InlineData(1_500_000_000_000, "1.50T")]
    public void Short_numbers_have_three_digits(double value, string shown) => Assert.Equal(shown, ShownNumber.Short(value));
}
