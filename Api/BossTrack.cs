using System;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Api;

/// <summary>Where a boss is on its track (#514)</summary>
internal static class BossTrack
{
    /// <summary>How much further along its path the boss can be before it leaks: 0 at the exit, past it, and without a boss</summary>
    internal static float DistanceToExit(Bloon? boss) =>
        boss?.path is { } path && boss.bloonModel is { } model
            ? Math.Max(0, ExitOf(path, model.radius) - boss.DistanceTraveled)
            : 0;

    /// <summary>
    /// How far along the path a bloon of this radius leaks: its radius past the path's <c>leakDist</c>, or at the end of the
    /// path when that comes first, as on Spa Pits. Measured in the game (58.2) on 13 maps and with radius 15, 40 and 80:
    /// right within 3 units. A path that leads into another, as some of Balance's do, has a <c>leakDist</c> of -1, and its
    /// end is used: bosses have a path of their own on such maps, but one put there by a mod can go that far for sure.
    /// </summary>
    internal static float ExitOf(Path path, float radius) =>
        path.leakDist < 0 ? path.Length : Math.Min(path.leakDist + radius, path.Length);

    /// <summary>How far along the path a bloon of this radius comes from off the map, where the game puts a new one</summary>
    internal static float EntryOf(Path path, float radius) => Math.Clamp(path.spawnDist - radius, 0, path.Length);
}
