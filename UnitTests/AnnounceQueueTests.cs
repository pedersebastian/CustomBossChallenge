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

    /// <summary>A boss mod that gives no time (NaN) gets the default three seconds, not a message that never ends</summary>
    [Fact]
    public void A_message_without_a_time_shows_for_three_seconds()
    {
        var queue = new AnnounceQueue();
        queue.Add("No time", float.NaN);
        Assert.False(queue.IsEmpty);
        Assert.NotNull(queue.Current(0));
        Assert.NotNull(queue.Current(2.9f));
        Assert.Null(queue.Current(3));
    }

    [Fact]
    public void The_fades_take_their_own_time_however_long_the_message()
    {
        var queue = new AnnounceQueue();
        queue.Add("Fades", 4);
        queue.Current(10);
        Assert.Equal(0.5f, queue.Current(10 + AnnounceQueue.FadeSeconds / 2)!.Value.Alpha, 3);
        Assert.Equal(0.5f, queue.Current(14 - AnnounceQueue.FadeSeconds / 2)!.Value.Alpha, 3);
    }

    /// <summary>The longest text there may be isn't cut: Cut would take the "&lt;3" for a tag that doesn't end</summary>
    [Fact]
    public void A_text_of_the_longest_length_is_kept_whole()
    {
        var queue = new AnnounceQueue();
        var text = new string('x', AnnounceQueue.MaxLength - 2) + "<3";
        queue.Add(text, 2);
        Assert.Equal(text, queue.Current(0)!.Value.Text);
    }

    [Fact]
    public void A_text_one_character_too_long_loses_only_that_one()
    {
        var queue = new AnnounceQueue();
        queue.Add(new string('x', AnnounceQueue.MaxLength) + "y", 2);
        Assert.Equal(new string('x', AnnounceQueue.MaxLength), queue.Current(0)!.Value.Text);
    }

    /// <summary>It was cut at the "&lt;", which left an empty message on the screen for its seconds (#504)</summary>
    [Fact]
    public void A_long_text_that_starts_with_a_lone_bracket_is_not_cut_to_nothing()
    {
        var queue = new AnnounceQueue();
        var text = "<3 " + new string('x', AnnounceQueue.MaxLength);
        queue.Add(text, 2);
        Assert.Equal(text[..AnnounceQueue.MaxLength], queue.Current(0)!.Value.Text);
    }
}
