using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The line the debug log gives about a boss's hooks (#450)</summary>
public class HookStatsTests
{
    private const long PerSecond = 1_000_000;

    [Fact]
    public void A_boss_without_hooks_has_no_line()
    {
        Assert.Null(new HookStats().Line("Frost", 1, PerSecond, null));
    }

    [Fact]
    public void The_line_has_calls_and_the_average_time_of_each_hook()
    {
        var stats = new HookStats();
        stats.Record("Frost", "OnTick", 10);
        stats.Record("Frost", "OnTick", 30);
        stats.Record("Frost", "OnSkull", 100);

        var line = stats.Line("Frost", 2, PerSecond, null)!;

        Assert.Contains("The boss Frost: tier 2 on the map", line);
        Assert.Contains("OnTick 2x, 20 us each", line);
        Assert.Contains("OnSkull 1x, 100 us each", line);
        Assert.Contains("SaveState gave nothing", line);
    }

    [Fact]
    public void Hooks_come_in_the_same_order_each_time()
    {
        var stats = new HookStats();
        stats.Record("Frost", "OnTick", 1);
        stats.Record("Frost", "ChangeMatchModel", 1);

        var line = stats.Line("Frost", 0, PerSecond, null)!;

        Assert.True(line.IndexOf("ChangeMatchModel", System.StringComparison.Ordinal) < line.IndexOf("OnTick", System.StringComparison.Ordinal));
        Assert.Contains("not on the map", line);
    }

    [Fact]
    public void The_saved_state_is_shown_on_one_line_and_cut_when_long()
    {
        var stats = new HookStats();
        stats.Record("Frost", "SaveState", 5);

        Assert.Contains("SaveState gave 7 characters: \"a b c d\"", stats.Line("Frost", 1, PerSecond, "a\nb\rc d")!);

        var long_ = new string('x', HookStats.StateShown + 20);
        var line = stats.Line("Frost", 1, PerSecond, long_)!;
        Assert.Contains($"{long_.Length} characters", line);
        Assert.Contains($"\"{new string('x', HookStats.StateShown)}\"...", line);
        Assert.DoesNotContain(new string('x', HookStats.StateShown + 1), line);
    }

    [Fact]
    public void Another_boss_is_not_mixed_in_and_clear_forgets()
    {
        var stats = new HookStats();
        stats.Record("Frost", "OnTick", 1);
        Assert.Null(stats.Line("Other", 1, PerSecond, null));

        stats.Clear();
        Assert.Null(stats.Line("Frost", 1, PerSecond, null));
    }

    /// <summary>A clock that gives no ticks per second makes no time, not a division by zero</summary>
    [Fact]
    public void A_clock_without_ticks_gives_no_time()
    {
        var stats = new HookStats();
        stats.Record("Frost", "OnTick", 10);
        Assert.Contains("OnTick 1x, 0 us each", stats.Line("Frost", 1, 0, null)!);
    }

    [Fact]
    public void A_state_as_long_as_what_is_shown_is_not_cut()
    {
        var state = new string('x', HookStats.StateShown);
        Assert.Equal($"\"{state}\"", HookStats.Shown(state));
        Assert.Equal($"\"{state}\"...", HookStats.Shown(state + "y"));
    }
}
