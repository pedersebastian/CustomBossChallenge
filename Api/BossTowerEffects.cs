using System;
using System.Collections.Generic;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss does to towers for a time (#439): freezing their attacks and locking their selling, upgrades and abilities. CBC keeps the list and
/// puts each back when its time is up, and all of them when the match ends, so a boss that forgets can't leave a tower frozen.
/// </summary>
internal static class BossTowerEffects
{
    internal const int Freeze = 0;
    internal const int LockSelling = 1;
    internal const int LockUpgrades = 2;
    internal const int LockAbilities = 3;

    private static readonly int[] Kinds = [Freeze, LockSelling, LockUpgrades, LockAbilities];

    private static readonly TimedEffects<IntPtr> Effects = new();
    private static readonly Dictionary<IntPtr, Tower> Towers = new();

    /// <summary>The towers within the radius of a point, with or without those the game calls sub-towers: made by another tower</summary>
    internal static List<Tower> Near(BossBloonManager? manager, float x, float y, float radius, bool includeSubTowers)
    {
        var near = new List<Tower>();
        if (manager?.sim == null) return near;
        foreach (var tower in BTD_Mod_Helper.Extensions.Il2CppGenericIEnumerableExt.ToList(manager.sim.towerManager.GetTowers()))
        {
            if (tower == null || tower.IsDestroyed) continue;
            if (!includeSubTowers && tower.towerModel.isSubTower) continue;
            var dx = tower.Position.X - x;
            var dy = tower.Position.Y - y;
            if (dx * dx + dy * dy <= radius * radius) near.Add(tower);
        }

        return near;
    }

    /// <summary>Turns the effect on for a number of seconds from now, held by the boss</summary>
    internal static bool Apply(BossBloonManager? manager, Tower? tower, int kind, float seconds, BossType boss = default) =>
        manager?.sim != null && Apply(tower, kind, (long) manager.sim.time.elapsed + BossTimer.Frames(seconds), boss);

    /// <summary>Turns the effect on for the tower until the frame, or makes the one that is on last until then</summary>
    /// <returns>Whether the effect was off and is on now</returns>
    internal static bool Apply(Tower? tower, int kind, long untilFrame, BossType boss = default)
    {
        if (tower == null || tower.IsDestroyed) return false;
        var key = tower.Pointer;
        if (!Effects.Apply(key, kind, untilFrame, (int) boss)) return false;
        Towers[key] = tower;
        Set(tower, kind, true);
        return true;
    }

    /// <summary>
    /// The boss lets go of the tower before the effect's time is up (#512). A boss ends only its own: one that another boss
    /// holds too stays on until that one lets go or runs out.
    /// </summary>
    /// <returns>Whether the effect was on and is off now</returns>
    internal static bool End(Tower? tower, int kind, BossType boss)
    {
        if (tower == null || !Effects.End(tower.Pointer, kind, (int) boss)) return false;
        Release([(tower.Pointer, kind)]);
        return true;
    }

    /// <summary>The boss lets go of every tower</summary>
    internal static void EndAll(BossType boss) => Release(Effects.EndAll((int) boss));

    internal static bool IsOn(Tower tower, int kind) => Effects.IsOn(tower.Pointer, kind);

    /// <summary>How long the effect is on still, 0 when it isn't and endless when it is for longer than any match</summary>
    internal static float SecondsLeft(Tower tower, int kind, long frame) => Effects.Until(tower.Pointer, kind) switch
    {
        null => 0,
        >= BossTimer.MaxFrames => float.PositiveInfinity,
        { } until => Math.Max(0, until - frame) / (float) BossTimer.FramesPerSecond
    };

    /// <summary>Each frame: what has run out is put back</summary>
    internal static void Expire(long frame)
    {
        if (Effects.Count == 0) return;
        Release(Effects.Expire(frame));
    }

    /// <summary>
    /// Runs <paramref name="make"/> with every effect that is on put back, and puts them on again when it is done. The
    /// round's save carries the game's own tower flags, and a reloaded round (Retry Last Round, Continue) has no effects
    /// table to put them back with, so a tower saved frozen or locked stayed so for good (#477). All in the same frame,
    /// the match never ticks without them.
    /// </summary>
    internal static T WithoutEffects<T>(Func<T> make)
    {
        if (Effects.Count == 0) return make();
        var on = new List<(Tower Tower, int Kind)>();
        foreach (var (key, tower) in Towers)
        {
            foreach (var kind in Kinds)
            {
                if (Effects.IsOn(key, kind)) on.Add((tower, kind));
            }
        }

        foreach (var (tower, kind) in on) Set(tower, kind, false);
        try
        {
            return make();
        }
        finally
        {
            foreach (var (tower, kind) in on)
            {
                // Not one that a boss let go of meanwhile
                if (IsOn(tower, kind)) Set(tower, kind, true);
            }
        }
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
            if (!Array.Exists(Kinds, kind => Effects.IsOn(key, kind))) Towers.Remove(key);
        }
    }

    private static void Set(Tower tower, int kind, bool on)
    {
        try
        {
            if (tower.IsDestroyed) return;
            switch (kind)
            {
                case Freeze:
                    tower.SetAttackingDisabled(on);
                    break;
                case LockSelling:
                    tower.SetSellingBlocked(on);
                    break;
                case LockUpgrades:
                    // The tiers a challenge blocks are the tower's own and stay as they are
                    tower.SetIsNotUpgradable(on, tower.path1NumBlockedTiers, tower.path2NumBlockedTiers, tower.path3NumBlockedTiers);
                    break;
                case LockAbilities:
                    tower.SetAbilitiesDisabled(on);
                    break;
            }
        }
        catch (Exception)
        {
            // The tower went with the match
        }
    }
}
