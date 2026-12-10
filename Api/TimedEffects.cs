using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Api;

/// <summary>
/// A list of effects that are on for a time and then go off (#439): which are on, until which frame, and which are to go
/// off now. Asking for one that is on already only makes it last longer. Kept free of the game's types for the unit tests;
/// the boss API's tower effects (freezing, locking selling) use it.
/// </summary>
/// <typeparam name="TKey">What the effect is on, like a tower</typeparam>
internal sealed class TimedEffects<TKey> where TKey : notnull
{
    private readonly Dictionary<(TKey Key, int Kind), long> until = new();

    /// <summary>How many effects are on</summary>
    public int Count => until.Count;

    /// <summary>Whether the effect is on</summary>
    public bool IsOn(TKey key, int kind) => until.ContainsKey((key, kind));

    /// <summary>
    /// Turns an effect on until <paramref name="untilFrame"/>, or makes the one that is on last until then if that is later
    /// </summary>
    /// <returns>Whether it was off and is on now: the caller does what turns it on</returns>
    public bool Apply(TKey key, int kind, long untilFrame)
    {
        if (until.TryGetValue((key, kind), out var current))
        {
            if (untilFrame > current) until[(key, kind)] = untilFrame;
            return false;
        }

        until[(key, kind)] = untilFrame;
        return true;
    }

    /// <summary>Takes the effects whose time is up off the list and gives them, for the caller to turn them off</summary>
    public List<(TKey Key, int Kind)> Expire(long frame)
    {
        var done = until.Where(pair => frame >= pair.Value).Select(pair => pair.Key).ToList();
        foreach (var effect in done) until.Remove(effect);
        return done;
    }

    /// <summary>Takes every effect off the list and gives them, for the caller to turn them off</summary>
    public List<(TKey Key, int Kind)> Clear()
    {
        var all = until.Keys.ToList();
        until.Clear();
        return all;
    }
}
