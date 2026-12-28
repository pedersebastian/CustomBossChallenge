using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Persistence;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>How a run went (#72), across retries and in the file a game is continued from</summary>
public class RunStatsTests
{
    private static readonly RunStats TwoTiers = RunStats.Empty.Arrived(1, 40).Beaten(1, 43, 150).Arrived(2, 60);

    [Fact]
    public void A_tier_has_its_rounds_and_the_lives_left()
    {
        Assert.Equal([new TierRun(1, 40, 43, 150), new TierRun(2, 60)], TwoTiers.Tiers);
        Assert.Equal(["40-43", "60-"], TwoTiers.Tiers.Select(RunStats.Rounds));
        Assert.Equal("60", RunStats.Rounds(new TierRun(2, 60, 60, 1)));
    }

    [Fact]
    public void A_tier_that_was_not_beaten_lasted_until_the_game_ended()
    {
        Assert.Equal(["40-43", "60-62"], TwoTiers.Tiers.Select(run => RunStats.RoundsUntil(run, 62)));
        Assert.Equal("60", RunStats.RoundsUntil(new TierRun(2, 60), 60));
    }

    [Fact]
    public void A_boss_the_game_puts_back_is_no_new_arrival()
    {
        Assert.Equal(TwoTiers.Tiers, TwoTiers.Arrived(2, 61).Tiers);
        Assert.Equal(TwoTiers.Tiers, TwoTiers.Beaten(1, 65, 3).Tiers);
    }

    [Fact]
    public void A_retry_takes_the_tiers_back_and_keeps_the_time()
    {
        var saved = RunStats.Empty.Arrived(1, 40) with {Seconds = 100};
        var retried = (TwoTiers with {Retries = 2, Seconds = 300}).RetriedFrom(saved);
        Assert.Equal([new TierRun(1, 40)], retried.Tiers);
        Assert.Equal((3, 300d), (retried.Retries, retried.Seconds));
        Assert.Empty(TwoTiers.RetriedFrom(null).Tiers);
    }

    [Fact]
    public void A_continued_game_knows_the_retries_noted_with_an_earlier_round()
    {
        var last = TwoTiers with {Retries = 1, Seconds = 90};
        var continued = RunStats.Continued(last, [RunStats.Empty with {Retries = 2, Seconds = 100}, null, last]);
        Assert.Equal(TwoTiers.Tiers, continued.Tiers);
        Assert.Equal((2, 100d), (continued.Retries, continued.Seconds));
        Assert.Equal(0, RunStats.Continued(null, [null]).Retries);
    }

    [Fact]
    public void The_file_keeps_it()
    {
        var options = new BossOptions();
        var text = ContinueFormat.Write(options, "{}", [
            new RoundSnapshot(41, 0, "{}"), new RoundSnapshot(61, 1, "{}", Stats: TwoTiers with {Retries = 1, Seconds = 12.5})
        ]);
        var snapshots = ContinueFormat.Read(text).Value!.Snapshots;
        Assert.Equal(TwoTiers.Tiers, snapshots[1].Stats!.Tiers);
        Assert.Equal((1, 12.5), (snapshots[1].Stats!.Retries, snapshots[1].Stats!.Seconds));
        Assert.Equal(1, text.Split("\"Stats\"").Length - 1);
    }

    [Theory]
    [InlineData(39, 0, "")]
    // A tier that comes on the round the game goes on with hasn't come yet
    [InlineData(40, 0, "")]
    [InlineData(43, 0, "1:40-")]
    [InlineData(43, 1, "1:40")]
    [InlineData(47, 1, "1:40 2:44-")]
    [InlineData(51, 3, "1:40 2:44 3:50")]
    public void A_file_from_before_it_was_kept_gets_what_the_round_tells(int round, int defeated, string tiers)
    {
        var options = new BossOptions {Tiers = 3, SpawnRounds = "40, 44, 50"};
        var file = ContinueFormat.Read(ContinueFormat.Write(options, "{}", [new RoundSnapshot(round, defeated, "{}")])).Value!;
        var stats = file.Snapshots.Single().Stats!;
        Assert.Equal(tiers, string.Join(" ", stats.Tiers.Select(run => $"{run.Tier}:{RunStats.Rounds(run)}")));
        Assert.All(stats.Tiers, run => Assert.Null(run.Lives));
        Assert.Equal((0, 0d), (stats.Retries, stats.Seconds));
    }

    [Fact]
    public void A_file_changed_by_hand_is_made_safe_to_show()
    {
        Assert.Empty(new RunStats(null!).Sanitized().Tiers);
        var odd = new RunStats([new(3, 80), null!, new(1, 40), new(1, 41), new(0, 5), new(99, 5), new(2, -1)], -4, double.NaN).Sanitized();
        Assert.Equal([1, 3], odd.Tiers.Select(run => run.Tier));
        Assert.Equal((0, 0d), (odd.Retries, odd.Seconds));
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(754.9, "12:34")]
    [InlineData(3723, "1:02:03")]
    [InlineData(-5, "0:00")]
    public void Play_time(double seconds, string shown) => Assert.Equal(shown, RunStats.PlayTime(seconds));
}
