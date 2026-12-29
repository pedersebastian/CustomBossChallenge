using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

public class FrameTimeTests
{
    [Theory]
    [InlineData(0.016f, 0.016f)]
    [InlineData(0.7f, 0.7f)] // A slow computer late in a game
    [InlineData(600, FrameTime.Longest)] // Ten minutes asleep
    [InlineData(-1, 0)]
    [InlineData(float.NaN, 0)]
    public void A_frame_counts_what_it_took_but_never_a_long_stall(float seconds, float played) =>
        Assert.Equal(played, FrameTime.Played(seconds));
}
