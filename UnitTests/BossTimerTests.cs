using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The boss timer counts simulation frames, 60 to a second (#438)</summary>
public class BossTimerTests
{
    [Fact]
    public void Seconds_are_sixty_frames_each_and_never_below_zero()
    {
        Assert.Equal(60, BossTimer.Frames(1));
        Assert.Equal(90, BossTimer.Frames(1.5f));
        Assert.Equal(0, BossTimer.Frames(-3));
        Assert.Equal(0, BossTimer.Frames(float.NaN));
    }

    [Fact]
    public void A_new_timer_is_not_running_and_is_never_due()
    {
        var timer = new BossTimer();
        Assert.False(timer.IsRunning);
        Assert.False(timer.IsDue(1_000_000));
        Assert.Equal(0, timer.SecondsLeft(5));
    }

    [Fact]
    public void A_started_timer_is_due_after_its_seconds_and_stays_due_until_stopped()
    {
        var timer = new BossTimer();
        timer.Start(100, 2);
        Assert.False(timer.IsDue(219));
        Assert.True(timer.IsDue(220));
        Assert.True(timer.IsDue(500));
        Assert.Equal(1f, timer.SecondsLeft(160), 3);
        timer.Stop();
        Assert.False(timer.IsDue(500));
    }

    [Fact]
    public void Fire_is_true_once()
    {
        var timer = new BossTimer();
        timer.Start(0, 1);
        Assert.False(timer.Fire(59));
        Assert.True(timer.Fire(60));
        Assert.False(timer.Fire(61));
        Assert.False(timer.IsRunning);
    }

    [Fact]
    public void Every_starts_on_the_first_call_and_goes_off_each_interval()
    {
        var timer = new BossTimer();
        var hits = 0;
        for (long frame = 0; frame <= 600; frame++)
        {
            if (timer.Every(frame, 2)) hits++;
        }
        Assert.Equal(5, hits);
    }

    [Fact]
    public void Every_after_a_long_pause_goes_off_once_not_in_a_burst()
    {
        var timer = new BossTimer();
        timer.Every(0, 1);
        Assert.True(timer.Every(1000, 1));
        Assert.False(timer.Every(1001, 1));
        Assert.True(timer.Every(1060, 1));
    }

    [Fact]
    public void Starting_again_with_seconds_left_carries_a_timer_over_a_retry()
    {
        var before = new BossTimer();
        before.Start(0, 10);
        var saved = before.SecondsLeft(240);

        var after = new BossTimer();
        after.Start(5000, saved);
        Assert.Equal(6f, saved, 3);
        Assert.True(after.IsDue(5360));
        Assert.False(after.IsDue(5359));
    }

    [Fact]
    public void A_stopped_timer_has_no_seconds_left()
    {
        var timer = new BossTimer();
        timer.Start(0, 10);
        timer.Stop();
        Assert.Equal(0, timer.SecondsLeft(60));
    }
}
