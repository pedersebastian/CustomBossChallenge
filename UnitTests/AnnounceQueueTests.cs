using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The messages a boss puts on the screen, one at a time (#446)</summary>
public class AnnounceQueueTests
{
    [Fact]
    public void Nothing_added_shows_nothing()
    {
        var queue = new AnnounceQueue();
        Assert.True(queue.IsEmpty);
        Assert.Null(queue.Current(0));
    }

    [Fact]
    public void A_message_fades_in_stays_and_fades_out()
    {
        var queue = new AnnounceQueue();
        queue.Add("Frost freezes your towers", 4);

        Assert.Equal(0f, queue.Current(10)!.Value.Alpha);
        Assert.Equal("Frost freezes your towers", queue.Current(10)!.Value.Text);
        Assert.Equal(1f, queue.Current(12)!.Value.Alpha);
        Assert.InRange(queue.Current(13.8f)!.Value.Alpha, 0.01f, 0.99f);
        Assert.Null(queue.Current(14));
        Assert.True(queue.IsEmpty);
    }

    [Fact]
    public void The_next_message_starts_when_the_one_before_is_over()
    {
        var queue = new AnnounceQueue();
        queue.Add("One", 2);
        queue.Add("Two", 2);

        Assert.Equal("One", queue.Current(0)!.Value.Text);
        Assert.Equal("One", queue.Current(1.9f)!.Value.Text);
        Assert.Equal("Two", queue.Current(2)!.Value.Text);
        Assert.Null(queue.Current(4));
    }

    [Fact]
    public void The_same_text_again_is_ignored_while_it_shows_or_waits()
    {
        var queue = new AnnounceQueue();
        queue.Add("Same", 2);
        queue.Current(0);
        queue.Add("Same", 2);
        queue.Add("Other", 2);
        queue.Add("Other", 2);

        Assert.Equal("Same", queue.Current(1)!.Value.Text);
        Assert.Equal("Other", queue.Current(2)!.Value.Text);
        Assert.Null(queue.Current(4));
    }

    [Fact]
    public void Empty_text_is_ignored_and_long_text_is_cut()
    {
        var queue = new AnnounceQueue();
        queue.Add("", 2);
        queue.Add("   ", 2);
        queue.Add(null, 2);
        Assert.True(queue.IsEmpty);

        queue.Add(new string('x', AnnounceQueue.MaxLength + 50), 2);
        Assert.Equal(AnnounceQueue.MaxLength, queue.Current(0)!.Value.Text.Length);
    }

    [Fact]
    public void Seconds_are_kept_between_one_and_ten()
    {
        var queue = new AnnounceQueue();
        queue.Add("Short", 0);
        Assert.NotNull(queue.Current(0));
        Assert.Null(queue.Current(AnnounceQueue.MinSeconds));

        queue.Add("Long", 1000);
        Assert.NotNull(queue.Current(0));
        Assert.Null(queue.Current(AnnounceQueue.MaxSeconds));
    }

    [Fact]
    public void Only_a_few_wait_and_the_oldest_waiting_goes()
    {
        var queue = new AnnounceQueue();
        queue.Add("Now", 1);
        queue.Current(0);
        for (var i = 1; i <= AnnounceQueue.MaxWaiting + 2; i++) queue.Add($"M{i}", 1);

        var seen = new System.Collections.Generic.List<string>();
        for (var time = 1f; queue.Current(time) is { } shown; time += 1f) seen.Add(shown.Text);

        Assert.Equal(AnnounceQueue.MaxWaiting, seen.Count);
        Assert.Equal("M3", seen[0]);
        Assert.Equal($"M{AnnounceQueue.MaxWaiting + 2}", seen[^1]);
    }

    [Fact]
    public void Clear_forgets_everything()
    {
        var queue = new AnnounceQueue();
        queue.Add("One", 2);
        queue.Add("Two", 2);
        queue.Current(0);
        queue.Clear();
        Assert.True(queue.IsEmpty);
        Assert.Null(queue.Current(1));
    }
}
