using System;
using System.Collections.Generic;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss does to towers for a time (#439): freezing their attacks and locking their selling. CBC keeps the list and
/// puts each back when its time is up, and all of them when the match ends, so a boss that forgets can't leave a tower frozen.
/// </summary>
internal static class BossTowerEffects
{
    internal const int Freeze = 0;
    internal const int LockSelling = 1;

    private static readonly TimedEffects<IntPtr> Effects = new();
    private static readonly Dictionary<IntPtr, Tower> Towers = new();

    /// <summary>The towers within the radius of a point</summary>
    internal static List<Tower> Near(BossBloonManager manager, float x, float y, float radius)
    {
        var near = new List<Tower>();
        if (manager.sim == null) return near;
        foreach (var tower in BTD_Mod_Helper.Extensions.Il2CppGenericIEnumerableExt.ToList(manager.sim.towerManager.GetTowers()))
        {
            if (tower == null || tower.IsDestroyed) continue;
            var dx = tower.Position.X - x;
            var dy = tower.Position.Y - y;
            if (dx * dx + dy * dy <= radius * radius) near.Add(tower);
        }

        return near;
    }

    /// <summary>Turns the effect on for a number of seconds from now</summary>
    internal static bool Apply(BossBloonManager manager, Tower? tower, int kind, float seconds) =>
        manager.sim != null && Apply(tower, kind, (long) manager.sim.time.elapsed + BossTimer.Frames(seconds));

    /// <summary>Turns the effect on for the tower until the frame, or makes the one that is on last until then</summary>
    /// <returns>Whether the effect was off and is on now</returns>
    internal static bool Apply(Tower? tower, int kind, long untilFrame)
    {
        if (tower == null || tower.IsDestroyed) return false;
        var key = tower.Pointer;
        if (!Effects.Apply(key, kind, untilFrame)) return false;
        Towers[key] = tower;
        Set(tower, kind, true);
        return true;
    }

    internal static bool IsOn(Tower tower, int kind) => Effects.IsOn(tower.Pointer, kind);

    /// <summary>Each frame: what has run out is put back</summary>
    internal static void Expire(long frame)
    {
        if (Effects.Count == 0) return;
        Release(Effects.Expire(frame));
    }

    /// <summary>The match is over: everything is put back</summary>
    internal static void ReleaseAll()
    {
        if (Effects.Count == 0 && Towers.Count == 0) return;
        Release(Effects.Clear());
        Towers.Clear();
    }

    private static void Release(List<(IntPtr Key, int Kind)> done)
    {
        foreach (var (key, kind) in done)
        {
            if (Towers.TryGetValue(key, out var tower)) Set(tower, kind, false);
        }

        // Only when every effect of the tower has been put back: a freeze and a lock that run out in the same frame are two
        // entries of the same tower, and the tower forgotten after the first left the second one on until the match ended
        foreach (var (key, _) in done)
        {
            if (!Effects.IsOn(key, Freeze) && !Effects.IsOn(key, LockSelling)) Towers.Remove(key);
        }
    }

    private static void Set(Tower tower, int kind, bool on)
    {
        try
        {
            if (tower.IsDestroyed) return;
            if (kind == Freeze) tower.SetAttackingDisabled(on);
            else tower.SetSellingBlocked(on);
        }
        catch (Exception)
        {
            // The tower went with the match
        }
    }
}
