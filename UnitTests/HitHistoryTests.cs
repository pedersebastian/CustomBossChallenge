using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The health a boss lost lately (#442)</summary>
public class HitHistoryTests
{
    [Fact]
    public void Nothing_lost_gives_zero()
    {
        var history = new HitHistory();
        history.Record(10, 0);
        Assert.Equal(0, history.Sum(10, 5));
        Assert.Equal(0, history.Biggest(10, 5));
    }

    [Fact]
    public void The_sum_and_biggest_count_only_the_window()
    {
        var history = new HitHistory();
        history.Record(0, 100);
        history.Record(120, 50);
        history.Record(130, 30);
        // 2 seconds back from frame 130 is after frame 10: the hit at frame 0 is out
        Assert.Equal(80, history.Sum(130, 2));
        Assert.Equal(50, history.Biggest(130, 2));
        Assert.Equal(180, history.Sum(130, 3));
        Assert.Equal(100, history.Biggest(130, 3));
    }

    [Fact]
    public void The_window_is_cut_off_at_the_longest_it_remembers()
    {
        var history = new HitHistory();
        history.Record(0, 10);
        history.Record(60 * 100, 5);
        Assert.Equal(5, history.Sum(60 * 100, 1000));
    }

    [Fact]
    public void Time_going_backwards_starts_over()
    {
        var history = new HitHistory();
        history.Record(1000, 70);
        history.Record(200, 5);
        Assert.Equal(5, history.Sum(200, 10));
    }

    [Fact]
    public void Clear_forgets_everything()
    {
        var history = new HitHistory();
        history.Record(5, 9);
        history.Clear();
        Assert.Equal(0, history.Sum(5, 10));
    }

    /// <summary>Late in a game the frame numbers are large: what was lost lately still counts</summary>
    [Fact]
    public void Late_in_a_game_the_recent_hits_still_count()
    {
        var history = new HitHistory();
        const long hourIn = 60L * 60 * 60;
        history.Record(hourIn, 40);
        history.Record(hourIn + 30, 2);
        Assert.Equal(42, history.Sum(hourIn + 30, 5));
        Assert.Equal(40, history.Biggest(hourIn + 30, 5));
    }

    [Fact]
    public void The_same_frame_again_is_not_time_going_backwards()
    {
        var history = new HitHistory();
        history.Record(100, 30);
        history.Record(100, 0);
        Assert.Equal(30, history.Sum(100, 1));
    }

    [Fact]
    public void A_hit_exactly_the_seconds_back_is_out()
    {
        var history = new HitHistory();
        history.Record(10, 7);
        history.Record(130, 1);
        Assert.Equal(1, history.Sum(130, 2));
        Assert.Equal(1, history.Biggest(130, 2));
    }

    /// <summary>
    /// The sums are the same with the old hits still there, so this looks inside: kept, they would pile up for the whole match
    /// and every question would go through them all
    /// </summary>
    [Fact]
    public void Hits_older_than_it_remembers_are_let_go()
    {
        var history = new HitHistory();
        history.Record(0, 10);
        history.Record(BossTimer.Frames(HitHistory.MaxSeconds) + 1, 5);
        var hits = typeof(HitHistory).GetField("hits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        Assert.Single((System.Collections.ICollection) hits.GetValue(history)!);
    }
}
