using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Odd numbers, names and texts a boss mod can hand the API (#478): a timer of endless seconds, spacing that isn't a
/// number, a name with spaces around it, a skull passed twice after a heal, a message cut in the middle of a character
/// </summary>
public class ApiEdgeValueTests
{
    public static IEnumerable<object[]> EndlessSeconds() =>
    [
        [float.PositiveInfinity], [float.MaxValue], [1e20f], [1.6e17f]
    ];

    [Theory]
    [MemberData(nameof(EndlessSeconds))]
    public void Endless_seconds_make_a_timer_that_never_goes_off(float seconds)
    {
        Assert.True(BossTimer.Frames(seconds) > 1_000_000_000_000L);
        Assert.True(BossTimer.Frames(seconds) > 0);

        var start = new BossTimer();
        start.Start(1000, seconds);
        Assert.False(start.IsDue(1001));
        Assert.False(start.IsDue(10_000_000));
        Assert.False(start.Fire(10_000_000));
        Assert.True(start.SecondsLeft(1001) > 1_000_000f);

        var every = new BossTimer();
        Assert.False(every.Every(1000, seconds));
        Assert.False(every.Every(1001, seconds));
        Assert.False(every.Every(10_000_000, seconds));
    }

    [Fact]
    public void Ordinary_seconds_are_as_before()
    {
        Assert.Equal(300, BossTimer.Frames(5));
        Assert.Equal(0, BossTimer.Frames(-1));
        Assert.Equal(0, BossTimer.Frames(float.NaN));
        Assert.Equal(0, BossTimer.Frames(float.NegativeInfinity));
    }

    [Fact]
    public void Spacing_or_offset_that_is_endless_gives_no_distances()
    {
        Assert.Empty(SpawnPlan.Distances(100, 0, float.PositiveInfinity, 3, 0, 1000));
        Assert.Empty(SpawnPlan.Distances(100, float.NegativeInfinity, float.PositiveInfinity, 3, 0, 1000));
        Assert.Empty(SpawnPlan.Distances(100, float.PositiveInfinity, 10, 3, 0, 1000));
        Assert.Empty(SpawnPlan.Distances(float.NegativeInfinity, 0, 10, 3, 0, 1000));
        Assert.Empty(SpawnPlan.Distances(100, 0, 10, 3, 0, float.PositiveInfinity));
        Assert.Equal([450f, 460f, 470f], SpawnPlan.Distances(500, -50, 10, 3, 0, 1000));
    }

    [Theory]
    [InlineData(" MyBoss ")]
    [InlineData("MyBoss ")]
    [InlineData(" MyBoss")]
    [InlineData("\tMyBoss")]
    public void A_name_with_spaces_around_it_is_a_problem_for_a_mod_that_asks(string name)
    {
        // Registering the boss refuses it, so the check a mod's own test makes must say the same (#420)
        Assert.NotNull(CbcApi.NameProblem(name));
        Assert.Null(CbcApi.NameProblem(name.Trim()));
    }

    [Fact]
    public void A_skull_is_told_once_per_tier_also_after_a_heal()
    {
        var told = new SkullsTold();
        // 0.80 -> 0.749 passes skull 1; healed to 0.76 and hit to 0.749 again passes it by the numbers
        Assert.Equal([1], told.Fresh(1, SkullMath.Crossed([0.75f, 0.5f, 0.25f], 0.80f, 0.749f)));
        Assert.Empty(told.Fresh(1, SkullMath.Crossed([0.75f, 0.5f, 0.25f], 0.76f, 0.749f)));
        Assert.Equal([2], told.Fresh(1, SkullMath.Crossed([0.75f, 0.5f, 0.25f], 0.749f, 0.49f)));
        Assert.Empty(told.Fresh(1, SkullMath.Crossed([0.75f, 0.5f, 0.25f], 0.6f, 0.4f)));
    }

    [Fact]
    public void A_new_tier_and_a_reset_tell_the_skulls_again()
    {
        var told = new SkullsTold();
        Assert.Equal([1, 2], told.Fresh(1, [1, 2]));
        Assert.Equal([1], told.Fresh(2, [1]));
        Assert.Empty(told.Fresh(2, [1]));
        told.Reset();
        Assert.Equal([1], told.Fresh(2, [1]));
    }

    [Fact]
    public void A_long_message_is_not_cut_in_the_middle_of_a_surrogate_pair()
    {
        var queue = new AnnounceQueue();
        // The emoji is two UTF-16 units at 119-120: cutting at 120 would leave half of it
        queue.Add(new string('a', AnnounceQueue.MaxLength - 1) + "\U0001F600 tail", 3);
        var text = queue.Current(0)!.Value.Text;
        Assert.True(text.Length <= AnnounceQueue.MaxLength);
        Assert.False(char.IsHighSurrogate(text[^1]), "The text ends with half an emoji");
    }

    [Fact]
    public void A_long_message_is_not_cut_in_the_middle_of_a_rich_text_tag()
    {
        var queue = new AnnounceQueue();
        queue.Add(new string('a', AnnounceQueue.MaxLength - 6) + "<color=#ff0000>red</color> after", 3);
        var text = queue.Current(0)!.Value.Text;
        Assert.True(text.Length <= AnnounceQueue.MaxLength);
        Assert.True(text.LastIndexOf('<') <= text.LastIndexOf('>'), $"The text ends inside a tag: {text[^12..]}");
    }

    [Fact]
    public void A_short_message_is_kept_as_it_is()
    {
        var queue = new AnnounceQueue();
        queue.Add("<b>Frost</b> \U0001F600 freezes your towers", 3);
        Assert.Equal("<b>Frost</b> \U0001F600 freezes your towers", queue.Current(0)!.Value.Text);
    }
}
