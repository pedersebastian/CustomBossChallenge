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
}
