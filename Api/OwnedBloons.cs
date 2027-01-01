using System;
using System.Collections.Generic;
using Il2CppAssets.Scripts.Simulation.Bloons;
using UnityEngine;

namespace CustomBossChallenge.Api;

/// <summary>
/// The bloons on the map that a boss owns, followed from when the game makes them (Mod Helper tells of every new bloon) until
/// they are gone, to find the ones that were popped. The game says so nowhere that a mod can listen: only bosses are told of to
/// the boss manager, and a patch on what every bloon goes through would cost the busiest rounds. So each is looked at once a
/// simulation frame, which costs what the boss's own bloons do and nothing in a match without any.
/// </summary>
internal static class OwnedBloons
{
    private sealed class Followed(Bloon bloon, string id)
    {
        public readonly Bloon Bloon = bloon;
        public readonly string Id = id;
        public Vector2 At;
        public bool Leaked;
        public readonly float? Size = BossModels.SizeOf(id);
    }

    private static readonly List<Followed> Here = [];

    /// <summary>The game made a bloon, by any way: a round, a boss, a saved game</summary>
    internal static void Created(Bloon? bloon)
    {
        if (!BossHooks.HasOwned || bloon?.bloonModel?.id is not { } id || !BossHooks.IsOwned(id)) return;
        // One that is used again is another bloon: the one it was is gone
        for (var i = Here.Count - 1; i >= 0; i--)
        {
            if (Here[i].Bloon.Pointer == bloon.Pointer) Here.RemoveAt(i);
        }

        Here.Add(new Followed(bloon, id) {At = PlaceOf(bloon)});
    }

    /// <summary>It leaked, and the game takes it off the map now: not a pop</summary>
    internal static void Leaked(Bloon bloon)
    {
        foreach (var followed in Here)
        {
            if (followed.Bloon.Pointer == bloon.Pointer) followed.Leaked = true;
        }
    }

    /// <summary>
    /// A simulation frame: the ones that are gone are let go of, and <paramref name="popped"/> is told of those that had no
    /// health left, or that are another bloon now (what was inside). One a mod took off the map with <c>Destroy</c> wasn't popped.
    /// </summary>
    internal static void Step(Action<Bloon, string, Vector2> popped)
    {
        for (var i = 0; i < Here.Count; i++)
        {
            var followed = Here[i];
            var bloon = followed.Bloon;
            var became = !bloon.IsDestroyed && bloon.bloonModel?.id is { } now && now != followed.Id;
            if (!bloon.IsDestroyed && !became)
            {
                followed.At = PlaceOf(bloon);
                // Here and not when it is made, so it stays whatever the game does to it after
                if (followed.Size is { } size && bloon.baseScale != size) bloon.baseScale = size;
                continue;
            }

            Here.RemoveAt(i--);
            if (!followed.Leaked && (became || bloon.health <= 0)) popped(bloon, followed.Id, followed.At);
        }
    }

    internal static void Clear() => Here.Clear();

    internal static Vector2 PlaceOf(Bloon bloon)
    {
        var at = bloon.Position;
        return new Vector2(at.X, at.Y);
    }
}
