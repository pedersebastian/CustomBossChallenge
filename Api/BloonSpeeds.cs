using System;
using System.Collections.Generic;
using Il2CppAssets.Scripts.Simulation.Bloons;

namespace CustomBossChallenge.Api;

/// <summary>
/// Bloons that a boss has made faster or slower for a time (<see cref="BossContext.SetBloonSpeed"/>), on the same multiplier as the boss's own
/// speed (<see cref="BossBody"/>). It costs nothing in a frame when there are none.
/// </summary>
internal static class BloonSpeeds
{
    private sealed class Changed(Bloon bloon)
    {
        public readonly Bloon Bloon = bloon;

        /// <summary>What the game had, what was put there, and how much it is multiplied by</summary>
        public float Track, Set, Speed;

        public long End;
    }

    private static readonly List<Changed> Here = [];

    /// <summary>How many there are, for tests</summary>
    internal static int Count => Here.Count;

    internal static bool Set(Bloon? bloon, float multiplier, float seconds, long frame)
    {
        if (bloon is not {IsDestroyed: false} || float.IsNaN(multiplier) || !(seconds > 0)) return false;
        var changed = Here.Find(other => other.Bloon.Pointer == bloon.Pointer);
        if (changed == null) Here.Add(changed = new Changed(bloon) {Track = bloon.trackSpeedMultiplier, Set = bloon.trackSpeedMultiplier});
        changed.Speed = Math.Clamp(multiplier, 0, 100);
        changed.End = float.IsPositiveInfinity(seconds) ? long.MaxValue : frame + Math.Max(1, BossTimer.Frames(seconds));
        Put(changed);
        return true;
    }

    /// <summary>The game made a bloon: one that it uses again isn't the one that was changed</summary>
    internal static void Created(Bloon? bloon)
    {
        if (Here.Count > 0 && bloon != null) Here.RemoveAll(other => other.Bloon.Pointer == bloon.Pointer);
    }

    internal static void Step(long frame)
    {
        for (var i = Here.Count - 1; i >= 0; i--)
        {
            var changed = Here[i];
            if (!changed.Bloon.IsDestroyed && frame < changed.End)
            {
                Put(changed);
                continue;
            }

            Here.RemoveAt(i);
            // Also on one that is gone, which the game may use again
            if (changed.Bloon.trackSpeedMultiplier == changed.Set) changed.Bloon.trackSpeedMultiplier = changed.Track;
        }
    }

    /// <summary>The match is over, and its bloons with it</summary>
    internal static void Clear() => Here.Clear();

    /// <summary>On top of the game's own multiplier, which is another one if it isn't what was put there</summary>
    private static void Put(Changed changed)
    {
        var bloon = changed.Bloon;
        if (bloon.trackSpeedMultiplier != changed.Set) changed.Track = bloon.trackSpeedMultiplier;
        bloon.trackSpeedMultiplier = changed.Set = changed.Track * changed.Speed;
    }
}
