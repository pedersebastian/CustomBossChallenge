using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Api;

/// <summary>
/// A list of effects that are on for a time and then go off (#439): which are on, until which frame, and which are to go
/// off now. Asking for one that is on already only makes it last longer. Several owners can hold the same effect: it is on
/// until the last of them has let go or run out (#512). Kept free of the game's types for the unit tests; the boss API's
/// tower effects (freezing, locking selling) use it, with the boss as the owner.
/// </summary>
/// <typeparam name="TKey">What the effect is on, like a tower</typeparam>
internal sealed class TimedEffects<TKey> where TKey : notnull
{
    private readonly Dictionary<(TKey Key, int Kind), Dictionary<int, long>> until = new();

    /// <summary>How many effects are on</summary>
    public int Count => until.Count;

    /// <summary>Whether the effect is on, whoever holds it</summary>
    public bool IsOn(TKey key, int kind) => until.ContainsKey((key, kind));

    /// <summary>The frame the effect goes off, the latest of those that hold it, or null when it isn't on</summary>
    public long? Until(TKey key, int kind) => until.TryGetValue((key, kind), out var owners) ? owners.Values.Max() : null;

    /// <summary>
    /// Turns an effect on until <paramref name="untilFrame"/>, or makes the one the owner has on last until then if that is
    /// later
    /// </summary>
    /// <returns>Whether it was off and is on now: the caller does what turns it on</returns>
    public bool Apply(TKey key, int kind, long untilFrame, int owner = 0)
    {
        if (until.TryGetValue((key, kind), out var owners))
        {
            if (!owners.TryGetValue(owner, out var current) || untilFrame > current) owners[owner] = untilFrame;
            return false;
        }

        until[(key, kind)] = new Dictionary<int, long> {[owner] = untilFrame};
        return true;
    }

    /// <summary>The owner lets go of the effect before its time is up</summary>
    /// <returns>Whether it was on and is off now: the caller does what turns it off. Not when another owner holds it</returns>
    public bool End(TKey key, int kind, int owner = 0)
    {
        if (!until.TryGetValue((key, kind), out var owners) || !owners.Remove(owner) || owners.Count > 0) return false;
        until.Remove((key, kind));
        return true;
    }

    /// <summary>The owner lets go of everything it holds</summary>
    /// <returns>What is off now, for the caller to turn off</returns>
    public List<(TKey Key, int Kind)> EndAll(int owner) => until.Keys.ToList().Where(effect => End(effect.Key, effect.Kind, owner)).ToList();

    /// <summary>Takes the effects whose time is up off the list and gives them, for the caller to turn them off</summary>
    public List<(TKey Key, int Kind)> Expire(long frame)
    {
        var done = new List<(TKey Key, int Kind)>();
        foreach (var (effect, owners) in until)
        {
            foreach (var owner in owners.Where(pair => frame >= pair.Value).Select(pair => pair.Key).ToList()) owners.Remove(owner);
            if (owners.Count == 0) done.Add(effect);
        }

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
