using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Api.Towers;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Weapons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a slowed tower has: every weapon takes longer between shots. A mutator, as the game's own buffs are, so it goes on top
/// of the upgrades and buffs of the tower and takes nothing with it when it goes. Not saved with the round, as nothing that a
/// boss does to a tower for a time is (#477).
/// </summary>
internal sealed class BossTowerSlow : ModMutator<float>
{
    /// <summary>Not in the round's save</summary>
    public override bool Saved => false;

    /// <summary>Makes the time between two shots <paramref name="data"/> times as long</summary>
    public override bool Mutate(Model baseModel, Model model, float data)
    {
        if (!model.Is<TowerModel>(out var tower)) return false;
        var changed = false;
        foreach (var weapon in tower.GetDescendants<WeaponModel>().ToList())
        {
            weapon.Rate *= data;
            changed = true;
        }

        return changed;
    }
}

/// <summary>The towers that bosses have slowed, how much, and until when</summary>
internal static class BossTowerSlows
{
    internal const float Slowest = 0.01f;

    private sealed class Slowed(Tower tower)
    {
        public readonly Tower Tower = tower;
        public readonly Dictionary<BossType, (float Speed, long Until)> By = new();
        /// <summary>What the tower has on it now, 1 for nothing</summary>
        public float On = 1;
    }

    private static readonly Dictionary<IntPtr, Slowed> Towers = new();

    internal static bool Apply(BossBloonManager? manager, Tower? tower, float speed, float seconds, BossType boss)
    {
        if (manager?.sim == null || tower == null || tower.IsDestroyed || !(seconds > 0) || !(speed < 1)) return false;
        if (!Towers.TryGetValue(tower.Pointer, out var slowed)) Towers[tower.Pointer] = slowed = new Slowed(tower);
        slowed.By[boss] = (Math.Max(Slowest, speed), (long) manager.sim.time.elapsed + BossTimer.Frames(seconds));
        Update(slowed);
        return true;
    }

    /// <summary>What the tower is slowed to now, 1 when it isn't</summary>
    internal static float SpeedOf(Tower tower) => Towers.TryGetValue(tower.Pointer, out var slowed) ? slowed.On : 1;

    internal static bool End(Tower? tower, BossType boss)
    {
        if (tower == null || !Towers.TryGetValue(tower.Pointer, out var slowed) || !slowed.By.Remove(boss)) return false;
        Update(slowed);
        return true;
    }

    internal static void EndAll(BossType boss)
    {
        foreach (var slowed in Towers.Values.ToList())
        {
            if (slowed.By.Remove(boss)) Update(slowed);
        }
    }

    /// <summary>Each frame: what has run out is over</summary>
    internal static void Expire(long frame)
    {
        if (Towers.Count == 0) return;
        foreach (var slowed in Towers.Values.ToList())
        {
            var over = slowed.By.Where(by => frame >= by.Value.Until).Select(by => by.Key).ToList();
            foreach (var boss in over) slowed.By.Remove(boss);
            if (over.Count > 0 || slowed.Tower.IsDestroyed) Update(slowed);
        }
    }

    /// <summary>
    /// The match is over: the towers went with it, and the slow isn't in the save, so there is nothing to take off. Taking it
    /// off makes the game work out the tower's model and upgrade prices again, which throws once the match is taken apart.
    /// </summary>
    internal static void Clear() => Towers.Clear();

    /// <summary>Gives the tower the slowest of what the bosses have on it</summary>
    private static void Update(Slowed slowed)
    {
        var speed = slowed.By.Count == 0 ? 1 : slowed.By.Values.Min(by => by.Speed);
        var tower = slowed.Tower;
        try
        {
            if (speed != slowed.On && !tower.IsDestroyed)
            {
                if (slowed.On < 1) tower.RemoveMutatorsById(ModContent.GetInstance<BossTowerSlow>().Id);
                if (speed < 1) PutOn(tower, 1 / speed);
            }
        }
        catch (Exception)
        {
            // The tower went with the match
        }

        slowed.On = speed;
        if (slowed.By.Count == 0 || tower.IsDestroyed) Towers.Remove(tower.Pointer);
    }

    /// <summary>The game lets nothing on a paragon that isn't said to be for one</summary>
    private static void PutOn(Tower tower, float longer)
    {
        if (!tower.IsParagonBased())
        {
            tower.AddMutator<BossTowerSlow>(longer);
            return;
        }

        var mutator = ModContent.GetInstance<BossTowerSlow>().Create((Newtonsoft.Json.Linq.JToken) new Newtonsoft.Json.Linq.JValue(longer));
        tower.AddParagonMutator(mutator, -1, true, true, false, false, -1);
    }
}
