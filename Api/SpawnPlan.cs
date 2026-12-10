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

    /// <summary>
    /// The distance of each bloon, in the track's units, kept on the track (from 0 to its length). Empty when there is
    /// nothing to spawn or a number isn't one.
    /// </summary>
    /// <param name="bossDistance">How far the boss has travelled</param>
    /// <param name="offset">Where the first one goes, from the boss: negative behind it, positive ahead</param>
    /// <param name="spacing">The distance between each and the one before it</param>
    /// <param name="pathLength">The track's length</param>
    internal static IReadOnlyList<float> Distances(float bossDistance, float offset, float spacing, int count, float pathLength)
    {
        if (count <= 0 || float.IsNaN(bossDistance) || float.IsNaN(offset) || float.IsNaN(spacing) || float.IsNaN(pathLength) || pathLength <= 0)
        {
            return Array.Empty<float>();
        }

        var distances = new float[Math.Min(count, MaxCount)];
        for (var i = 0; i < distances.Length; i++)
        {
            distances[i] = Math.Clamp(bossDistance + offset + i * spacing, 0f, pathLength);
        }
        return distances;
    }
}
