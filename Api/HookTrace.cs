using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;

namespace CustomBossChallenge.Api;

/// <summary>
/// Counts the calls CBC makes into each boss, by hook, so a boss mod's test can check that and when its hooks ran
/// (<see cref="Testing.BossModTest.HookCalls"/>). With the environment variable <see cref="Variable"/> set to 1 the log
/// also says when each hook of each boss is first called in a match, which is how an author sees the order of the hooks.
/// Set to 2 it also times each hook and logs, every <see cref="ReportEverySeconds"/> seconds of the match, a line per boss
/// with its tier on the map, each hook's calls and average time, and the last state <c>SaveState</c> gave (#450).
/// Counting a hook that was counted before allocates nothing, so the per-frame hooks can be counted too.
/// </summary>
internal static class HookTrace
{
    /// <summary>The environment variable that turns the log of the first call of each hook on</summary>
    public const string Variable = "CBC_TRACE_HOOKS";

    private static readonly Dictionary<string, int> Counts = new();
    private static readonly Dictionary<(string Boss, string Hook), string> Keys = new();
    private static readonly HashSet<string> Logged = new();
    private static int level = LevelNow();
    private static readonly HookStats Stats = new();
    private static readonly Dictionary<string, string> Saved = new();
    private static readonly Dictionary<string, (int Count, string First)> Failures = new();

    /// <summary>How often, in seconds of the match, the line per boss is logged at level 2</summary>
    public const int ReportEverySeconds = 10;

    /// <summary>Whether hooks are timed and reported: <see cref="Variable"/> is 2</summary>
    public static bool Detailed => level >= 2;

    private static int LevelNow() => Environment.GetEnvironmentVariable(Variable) switch {"1" => 1, "2" => 2, _ => 0};

    /// <summary>A call of <paramref name="hook"/> of <paramref name="boss"/> (its name)</summary>
    /// <param name="tier">The tier the call is about, for the log; 0 for none</param>
    public static void Count(string boss, string hook, int tier = 0)
    {
        if (!Keys.TryGetValue((boss, hook), out var key)) Keys[(boss, hook)] = key = boss + "/" + hook;
        Counts[key] = Counts.TryGetValue(key, out var count) ? count + 1 : 1;
        if (level >= 1 && Logged.Add(key))
        {
            ModHelper.Msg<CustomBossChallenge>($"The boss {boss}: first {hook}{(tier > 0 ? $" (tier {tier})" : "")} in this match");
        }
    }

    /// <summary>
    /// A call of <paramref name="hook"/> of <paramref name="boss"/> threw. <see cref="Count"/> counted it too, as it counts the
    /// call before it is made, so a test that only asks whether a hook was called can't tell that it threw every time.
    /// </summary>
    public static void Failed(string boss, string hook, Exception error)
    {
        var key = boss + "/" + hook;
        Failures[key] = Failures.TryGetValue(key, out var seen)
            ? (seen.Count + 1, seen.First)
            : (1, error.GetType().Name + ": " + error.Message);
    }

    /// <summary>How many times the hook of the boss (its name) threw since <see cref="Reset"/></summary>
    public static int FailuresOf(string boss, string hook) =>
        Failures.TryGetValue(boss + "/" + hook, out var seen) ? seen.Count : 0;

    /// <summary>The hooks that threw since <see cref="Reset"/>, as "boss/hook: how often, and the first error"</summary>
    public static IReadOnlyList<string> FailureLines() =>
        Failures.Select(pair => $"{pair.Key}: {pair.Value.Count} time(s), the first {pair.Value.First}").ToList();

    /// <summary>A match starts: the log says again which hook comes first, and the switch is read again</summary>
    public static void NewMatch()
    {
        Logged.Clear();
        Stats.Clear();
        Saved.Clear();
        level = LevelNow();
    }

    /// <summary>A call of the hook of the boss took <paramref name="ticks"/> Stopwatch ticks (level 2 only)</summary>
    public static void Time(string boss, string hook, long ticks) => Stats.Record(boss, hook, ticks);

    /// <summary>What <c>SaveState</c> of the boss gave, for the report (level 2 only)</summary>
    public static void NoteSaved(string boss, string? state)
    {
        if (state == null) Saved.Remove(boss);
        else Saved[boss] = state;
    }

    /// <summary>The line about the boss for the log, or null when it has had no hook</summary>
    public static string? Report(string boss, int tier) =>
        Stats.Line(boss, tier, System.Diagnostics.Stopwatch.Frequency, Saved.TryGetValue(boss, out var saved) ? saved : null);

    /// <summary>How many times the hook of the boss (its name) was called since <see cref="Reset"/></summary>
    public static int CountOf(string boss, string hook) =>
        Counts.TryGetValue(boss + "/" + hook, out var count) ? count : 0;

    /// <summary>Every hook of the boss (its name) that was called since <see cref="Reset"/>, with how often</summary>
    public static string CallsOf(string boss) => Counts.Where(pair => pair.Key.StartsWith(boss + "/", StringComparison.Ordinal)).ToList() is {Count: > 0} calls
        ? string.Join(", ", calls.Select(pair => $"{pair.Key[(boss.Length + 1)..]} {pair.Value}"))
        : "none called";

    /// <summary>Forgets every count: each test starts from none</summary>
    public static void Reset()
    {
        Counts.Clear();
        Failures.Clear();
        Logged.Clear();
        Stats.Clear();
        Saved.Clear();
    }
}
