using System;
using System.Collections.Generic;
using BTD_Mod_Helper;

namespace CustomBossChallenge.Api;

/// <summary>
/// Counts the calls CBC makes into each boss, by hook, so a boss mod's test can check that and when its hooks ran
/// (<see cref="Testing.BossModTest.HookCalls"/>). With the environment variable <see cref="Variable"/> set to 1 the log
/// also says when each hook of each boss is first called in a match, which is how an author sees the order of the hooks.
/// Counting a hook that was counted before allocates nothing, so the per-frame hooks can be counted too.
/// </summary>
internal static class HookTrace
{
    /// <summary>The environment variable that turns the log of the first call of each hook on</summary>
    public const string Variable = "CBC_TRACE_HOOKS";

    private static readonly Dictionary<string, int> Counts = new();
    private static readonly Dictionary<(string Boss, string Hook), string> Keys = new();
    private static readonly HashSet<string> Logged = new();
    private static bool logging = Environment.GetEnvironmentVariable(Variable) == "1";

    /// <summary>A call of <paramref name="hook"/> of <paramref name="boss"/> (its name)</summary>
    /// <param name="tier">The tier the call is about, for the log; 0 for none</param>
    public static void Count(string boss, string hook, int tier = 0)
    {
        if (!Keys.TryGetValue((boss, hook), out var key)) Keys[(boss, hook)] = key = boss + "/" + hook;
        Counts[key] = Counts.TryGetValue(key, out var count) ? count + 1 : 1;
        if (logging && Logged.Add(key))
        {
            ModHelper.Msg<CustomBossChallenge>($"The boss {boss}: first {hook}{(tier > 0 ? $" (tier {tier})" : "")} in this match");
        }
    }

    /// <summary>A match starts: the log says again which hook comes first, and the switch is read again</summary>
    public static void NewMatch()
    {
        Logged.Clear();
        logging = Environment.GetEnvironmentVariable(Variable) == "1";
    }

    /// <summary>How many times the hook of the boss (its name) was called since <see cref="Reset"/></summary>
    public static int CountOf(string boss, string hook) =>
        Counts.TryGetValue(boss + "/" + hook, out var count) ? count : 0;

    /// <summary>Forgets every count: each test starts from none</summary>
    public static void Reset()
    {
        Counts.Clear();
        Logged.Clear();
    }
}
