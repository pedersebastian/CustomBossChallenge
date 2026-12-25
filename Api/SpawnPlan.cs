using System;
using System.Collections.Generic;

namespace CustomBossChallenge.Api;

/// <summary>
/// Where along the track the bloons of <c>SpawnOwned</c> (#447) are put: the boss's distance plus an offset, then one
/// <c>spacing</c> further for each. Kept free of the game's types for the unit tests.
/// </summary>
internal static class SpawnPlan
{
    /// <summary>The most bloons one call spawns: a boss that asks for more by mistake can't flood the game</summary>
    internal const int MaxCount = 100;

    /// <summary>How far before the exit the last place on the track is: where it is, is known within 3</summary>
    internal const float ExitMargin = 5;

    /// <summary>
    /// The distance of each bloon, in the track's units, kept on the track: from where bloons come in to just before they
    /// leak. Empty when there is nothing to spawn or a number isn't one.
    /// </summary>
    /// <param name="bossDistance">How far the boss has travelled</param>
    /// <param name="offset">Where the first one goes, from the boss: negative behind it, positive ahead</param>
    /// <param name="spacing">The distance between each and the one before it</param>
    /// <param name="entry">Where on the track the bloon comes in</param>
    /// <param name="exit">Where on the track the bloon leaks</param>
    internal static IReadOnlyList<float> Distances(float bossDistance, float offset, float spacing, int count,
        float entry, float exit)
    {
        if (count <= 0 || !IsNumber(bossDistance) || !IsNumber(offset) || !IsNumber(spacing) || !IsNumber(entry) ||
            !IsNumber(exit) || exit <= 0)
        {
            return Array.Empty<float>();
        }

        var last = Math.Max(0, exit - ExitMargin);
        var first = Math.Clamp(entry, 0, last);
        var distances = new float[Math.Min(count, MaxCount)];
        for (var i = 0; i < distances.Length; i++)
        {
            distances[i] = Math.Clamp(bossDistance + offset + i * spacing, first, last);
        }
        return distances;
    }

    /// <summary>A number a distance can be made of: not NaN, and not endless, which would give NaN (0 x endless) (#478)</summary>
    private static bool IsNumber(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
