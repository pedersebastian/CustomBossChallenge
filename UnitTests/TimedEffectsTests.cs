using System.Linq;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>Effects on towers that are on for a time (#439)</summary>
public class TimedEffectsTests
{
    [Fact]
    public void An_effect_is_on_until_its_frame_and_then_given_back_once()
    {
        var effects = new TimedEffects<string>();
        Assert.True(effects.Apply("tower1", 0, 100));
        Assert.True(effects.IsOn("tower1", 0));
        Assert.Empty(effects.Expire(99));
        Assert.Equal([("tower1", 0)], effects.Expire(100));
        Assert.False(effects.IsOn("tower1", 0));
        Assert.Empty(effects.Expire(200));
    }

    [Fact]
    public void Asking_again_only_makes_it_last_longer_and_never_shorter()
    {
        var effects = new TimedEffects<string>();
        Assert.True(effects.Apply("t", 0, 100));
        Assert.False(effects.Apply("t", 0, 300));
        Assert.False(effects.Apply("t", 0, 50));
        Assert.Empty(effects.Expire(299));
        Assert.Single(effects.Expire(300));
    }

    [Fact]
    public void Kinds_and_towers_are_apart()
    {
        var effects = new TimedEffects<string>();
        Assert.True(effects.Apply("t", 0, 100));
        Assert.True(effects.Apply("t", 1, 200));
        Assert.True(effects.Apply("u", 0, 100));
        Assert.Equal(3, effects.Count);
        Assert.Equal(2, effects.Expire(100).Count);
        Assert.True(effects.IsOn("t", 1));
    }

    [Fact]
    public void Clear_gives_everything_back()
    {
        var effects = new TimedEffects<int>();
        effects.Apply(1, 0, 1000);
        effects.Apply(2, 1, 2000);
        Assert.Equal(2, effects.Clear().Count);
        Assert.Equal(0, effects.Count);
    }

    [Fact]
    public void An_effect_can_end_before_its_time_once()
    {
        var effects = new TimedEffects<string>();
        effects.Apply("t", 0, 100);
        effects.Apply("t", 1, 100);
        Assert.True(effects.End("t", 0));
        Assert.False(effects.IsOn("t", 0));
        Assert.True(effects.IsOn("t", 1));
        Assert.False(effects.End("t", 0));
        Assert.False(effects.End("u", 0));
        Assert.Equal([("t", 1)], effects.Expire(100));
        Assert.True(effects.Apply("t", 0, 200));
    }

    [Fact]
    public void An_effect_two_owners_hold_is_on_until_both_have_let_go()
    {
        var effects = new TimedEffects<string>();
        Assert.True(effects.Apply("t", 0, 100, owner: 1));
        Assert.False(effects.Apply("t", 0, 200, owner: 2));
        Assert.False(effects.End("t", 0, owner: 3));
        Assert.False(effects.End("t", 0, owner: 1));
        Assert.True(effects.IsOn("t", 0));
        Assert.True(effects.End("t", 0, owner: 2));
        Assert.Equal(0, effects.Count);
    }

    [Fact]
    public void The_shorter_of_two_owners_running_out_leaves_the_effect_on()
    {
        var effects = new TimedEffects<string>();
        effects.Apply("t", 0, 100, owner: 1);
        effects.Apply("t", 0, 200, owner: 2);
        Assert.Empty(effects.Expire(150));
        Assert.True(effects.End("t", 0, owner: 2));
    }

    [Fact]
    public void An_owner_that_lets_go_of_everything_leaves_what_others_hold()
    {
        var effects = new TimedEffects<string>();
        effects.Apply("t", 0, 100, owner: 1);
        effects.Apply("t", 1, 100, owner: 1);
        effects.Apply("u", 0, 100, owner: 1);
        effects.Apply("u", 0, 100, owner: 2);
        Assert.Equal([("t", 0), ("t", 1)], effects.EndAll(1).Order());
        Assert.True(effects.IsOn("u", 0));
        Assert.Empty(effects.EndAll(1));
        Assert.Equal([("u", 0)], effects.EndAll(2));
    }
}
