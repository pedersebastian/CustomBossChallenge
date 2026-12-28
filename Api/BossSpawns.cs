using BTD_Mod_Helper;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>A boss's own bloons put on the track relative to the boss (#447)</summary>
internal static class BossSpawns
{
    private static readonly System.Collections.Generic.HashSet<string> Told = new();

    /// <summary>
    /// Spawns <paramref name="count"/> bloons of the boss's own <paramref name="id"/> (one in its
    /// <c>OwnedBloonIds</c>) on the track, the first at <paramref name="offset"/> from the boss.
    /// </summary>
    /// <returns>How many were spawned</returns>
    internal static int SpawnOwned(BossBloonManager? manager, Bloon? boss, string id, int count, float spacing, float offset)
    {
        if (manager?.sim?.map?.spawner is not { } spawner || boss == null) return 0;
        if (!BossHooks.IsOwned(id))
        {
            TellOnce(id, $"SpawnOwned was asked for {id}, which no boss in the match lists in OwnedBloonIds: nothing spawned");
            return 0;
        }

        var model = InGame.instance?.GetGameModel() is { } game && game.DoesBloonExist(id) ? game.GetBloon(id) : null;
        if (model == null)
        {
            TellOnce(id, $"SpawnOwned was asked for {id}, which the game has no model for: nothing spawned");
            return 0;
        }

        if (boss.path is not { } path) return 0;
        var round = BossRounds.CurrentIndex;
        var spawned = 0;
        foreach (var distance in SpawnPlan.Distances(boss.DistanceTraveled, offset, spacing, count,
                     BossTrack.EntryOf(path, model.radius), BossTrack.ExitOf(path, model.radius)))
        {
            // The game picks the path and counts a new bloon's distance from where bloons come into view, not from the
            // path's start as DistanceTraveled does, so it is put in its place afterwards (#447)
            if (spawner.Emit(model, round, spawned, 0, false) is not { } bloon) continue;
            bloon.SetPath(path, distance, true);
            spawned++;
        }
        return spawned;
    }

    /// <summary>The boss's own bloons on the map, all of them or those of one id</summary>
    internal static System.Collections.Generic.List<Bloon> OwnedOnMap(BossBloonManager? manager, BossType boss, string? id)
    {
        var owned = new System.Collections.Generic.List<Bloon>();
        if (!BossHooks.HasOwned || manager?.sim?.map?.spawner == null || InGame.instance == null) return owned;
        foreach (var bloon in InGame.instance.GetBloons())
        {
            if (bloon is not {IsDestroyed: false} || bloon.bloonModel?.id is not { } its) continue;
            if (id != null ? its == id && BossHooks.IsOwned(its) : BossHooks.IsOwnedBy(boss, its)) owned.Add(bloon);
        }

        return owned;
    }

    /// <summary>The bloons on the map near a point, without bosses and their segments</summary>
    internal static System.Collections.Generic.List<Bloon> Near(BossBloonManager? manager, float x, float y, float radius)
    {
        var near = new System.Collections.Generic.List<Bloon>();
        if (manager?.sim == null || InGame.instance == null) return near;
        foreach (var bloon in InGame.instance.GetBloons())
        {
            if (bloon is not {IsDestroyed: false} || bloon.bloonModel is not { } model || model.isBoss || model.isBossSegment) continue;
            var (dx, dy) = (bloon.Position.X - x, bloon.Position.Y - y);
            if (dx * dx + dy * dy <= radius * radius) near.Add(bloon);
        }

        return near;
    }

    private static void TellOnce(string id, string message)
    {
        if (Told.Add(id)) ModHelper.Warning<CustomBossChallenge>(message);
    }
}
