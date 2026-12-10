using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>Where the bloons of SpawnOwned go along the track (#447)</summary>
public class SpawnPlanTests
{
    [Fact]
    public void Each_bloon_is_one_spacing_further_from_the_offset()
    {
        Assert.Equal([450f, 460f, 470f], SpawnPlan.Distances(500, -50, 10, 3, 1000));
    }

    [Fact]
    public void Ahead_of_the_boss_is_a_positive_offset()
    {
        Assert.Equal([550f, 600f], SpawnPlan.Distances(500, 50, 50, 2, 1000));
    }

    [Fact]
    public void The_track_ends_are_kept()
    {
        Assert.Equal([0f, 0f, 30f], SpawnPlan.Distances(10, -40, 30, 3, 1000));
        Assert.Equal([980f, 1000f, 1000f], SpawnPlan.Distances(960, 20, 20, 3, 1000));
    }

    [Fact]
    public void Nothing_to_spawn_gives_no_distances()
    {
        Assert.Empty(SpawnPlan.Distances(500, 0, 10, 0, 1000));
        Assert.Empty(SpawnPlan.Distances(500, 0, 10, -3, 1000));
        Assert.Empty(SpawnPlan.Distances(500, 0, 10, 3, 0));
    }

    [Fact]
    public void A_number_that_is_not_one_gives_no_distances()
    {
        Assert.Empty(SpawnPlan.Distances(float.NaN, 0, 10, 3, 1000));
        Assert.Empty(SpawnPlan.Distances(500, float.NaN, 10, 3, 1000));
        Assert.Empty(SpawnPlan.Distances(500, 0, float.NaN, 3, 1000));
        Assert.Empty(SpawnPlan.Distances(500, 0, 10, 3, float.NaN));
    }

    [Fact]
    public void Too_many_are_cut_to_the_most_one_call_may_spawn()
    {
        Assert.Equal(SpawnPlan.MaxCount, SpawnPlan.Distances(0, 0, 1, 100_000, 1_000_000).Count);
    }
}
