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
}
