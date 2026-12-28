using System;
using System.Collections.Generic;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

public class DelayedActionsTests
{
    private static readonly IntPtr Boss = new(1), Next = new(2);
    private readonly DelayedActions<List<string>> later = new();
    private readonly List<string> done = [];
    private readonly List<string> failed = [];

    private void Run(long frame, IntPtr body) => later.Run(frame, body, done, e => failed.Add(e.Message));

    [Fact]
    public void Done_once_when_the_time_is_up()
    {
        later.Add(100, 2, Boss, to => to.Add("hit"));
        Run(219, Boss);
        Assert.Empty(done);
        Run(220, Boss);
        Run(221, Boss);
        Assert.Equal(["hit"], done);
        Assert.Equal(0, later.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(float.NaN)]
    public void Without_a_time_it_is_the_next_frame(float seconds)
    {
        later.Add(100, seconds, Boss, to => to.Add("hit"));
        Run(100, Boss);
        Assert.Empty(done);
        Run(101, Boss);
        Assert.Single(done);
    }

    [Fact]
    public void Endless_never_comes()
    {
        later.Add(long.MaxValue / 4, float.PositiveInfinity, Boss, to => to.Add("hit"));
        Run(long.MaxValue / 4 + 1_000_000, Boss);
        Assert.Empty(done);
        Assert.Equal(1, later.Count);
    }

    [Fact]
    public void Dropped_when_its_boss_is_gone_and_not_done_by_the_next_one()
    {
        later.Add(0, 1, Boss, to => to.Add("boss"));
        later.Add(0, 1, IntPtr.Zero, to => to.Add("match"));
        Run(30, IntPtr.Zero);
        Assert.Equal(1, later.Count);
        Run(60, Next);
        Assert.Equal(["match"], done);
    }

    [Fact]
    public void In_the_order_they_are_due_when_several_are()
    {
        later.Add(0, 1, Boss, to => to.Add("b"));
        later.Add(0, 0.5f, Boss, to => to.Add("a"));
        Run(200, Boss);
        Assert.Equal(["a", "b"], done);
    }

    [Fact]
    public void One_that_throws_doesnt_stop_the_others_and_one_may_ask_for_another()
    {
        later.Add(0, 1, Boss, _ => throw new InvalidOperationException("oh"));
        later.Add(0, 1, Boss, _ => later.Add(60, 0, Boss, to => to.Add("again")));
        Run(60, Boss);
        Assert.Equal(["oh"], failed);
        Assert.Empty(done);
        Run(61, Boss);
        Assert.Equal(["again"], done);
    }

    [Fact]
    public void Cleared()
    {
        later.Add(0, 1, Boss, to => to.Add("hit"));
        later.Clear();
        Run(100, Boss);
        Assert.Empty(done);
    }
}
