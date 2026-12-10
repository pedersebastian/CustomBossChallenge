using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CustomBossChallenge.Api;

/// <summary>
/// What each hook of each boss has cost in a match (#450): calls and time, put into one log line a boss author can read
/// while building the boss. Only used when <c>CBC_TRACE_HOOKS=2</c>. Kept free of the game's types for the unit tests.
/// </summary>
internal sealed class HookStats
{
    /// <summary>The longest saved state the line shows; the rest is cut</summary>
    internal const int StateShown = 80;

    private readonly Dictionary<string, Dictionary<string, (int Calls, long Ticks)>> bosses = new();

    /// <summary>A call of the hook of the boss that took <paramref name="ticks"/> (Stopwatch ticks)</summary>
    internal void Record(string boss, string hook, long ticks)
    {
        if (!bosses.TryGetValue(boss, out var hooks)) bosses[boss] = hooks = new Dictionary<string, (int, long)>();
        hooks.TryGetValue(hook, out var seen);
        hooks[hook] = (seen.Calls + 1, seen.Ticks + ticks);
    }

    /// <summary>Forgets every call: a match starts</summary>
    internal void Clear() => bosses.Clear();

    /// <summary>
    /// The line for the boss: which tier is on the map, each hook it has had with its calls and the average time of one, and
    /// the last state its <c>SaveState</c> gave. Null when the boss has had no hook this match.
    /// </summary>
    /// <param name="tier">The tier of this boss on the map, or 0 when another boss or none is</param>
    /// <param name="ticksPerSecond">Stopwatch ticks in a second, to turn the time into microseconds</param>
    /// <param name="saved">What <c>SaveState</c> gave last, or null when it has given nothing</param>
    internal string? Line(string boss, int tier, long ticksPerSecond, string? saved)
    {
        if (!bosses.TryGetValue(boss, out var hooks) || hooks.Count == 0) return null;

        var line = new StringBuilder($"The boss {boss}: ");
        line.Append(tier > 0 ? $"tier {tier} on the map" : "not on the map");
        foreach (var (hook, (calls, ticks)) in hooks.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var micros = ticksPerSecond > 0 ? ticks * 1_000_000.0 / ticksPerSecond / calls : 0;
            line.Append($"; {hook} {calls}x, {micros:0.#} us each");
        }
        line.Append("; SaveState gave ").Append(saved == null ? "nothing" : $"{saved.Length} characters: {Shown(saved)}");
        return line.ToString();
    }

    /// <summary>The state on one line, cut at <see cref="StateShown"/> characters</summary>
    internal static string Shown(string state)
    {
        var oneLine = state.Replace('\r', ' ').Replace('\n', ' ');
        return oneLine.Length <= StateShown ? $"\"{oneLine}\"" : $"\"{oneLine[..StateShown]}\"...";
    }
}
