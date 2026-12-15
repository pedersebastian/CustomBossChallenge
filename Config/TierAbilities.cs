using System;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;

namespace CustomBossChallenge.Config;

/// <summary>
/// Makes the abilities of the extra tiers (6-10) stronger than tier 5's (#467), boss by boss:
/// <list type="bullet">
/// <item>Bloonarius: the strongest attack spawns one and a half more BADs per tier, the others 50 % more bloons.</item>
/// <item>Diamondback: every spawn gets 50 % more bloons per tier.</item>
/// <item>Vortex: the stun lasts 3 s longer and reaches 5 further per tier.</item>
/// <item>Blastapopoulos: its fireballs stun 0.5 s longer and its cooldown zone slows abilities 5 % more per tier.</item>
/// <item>Dreadbloon: its armour grows like its health, and it sends more rocks, faster (Elite also takes more damage off).</item>
/// <item>Phayze: its shield grows like its health and gives 0.05 more speed per tier. What it gets per skull is left
/// alone, as it already grows at every skull.</item>
/// <item>Lych: its tombstones have more health, come more often (Elite: and fall faster).</item>
/// </list>
/// Only the cloned tier's own actions are changed, never the shared tier 5 model or the models it refers to, and the
/// numbers always start from tier 5's, so making a tier again gives the same result.
/// </summary>
public static class TierAbilities
{
    private const string Bloonarius = "Bloonarius";
    private const string Diamondback = "Diamondback";
    private const string StrongSpawn = "StrongSpawn";

    /// <summary>
    /// Bloons spawned one after another closer than this would lie on top of each other
    /// </summary>
    private const float MinSpawnInterval = 0.4f;

    /// <summary>
    /// The fastest Dreadbloon sends rocks, and the shortest time between Lych's tombstones (seconds)
    /// </summary>
    private const double MinRockInterval = 0.75;
    private const double MinTombstoneInterval = 5;

    /// <summary>
    /// The blastapopoulos cooldown zone can't make abilities slower than this much (a fraction of the cooldown)
    /// </summary>
    private const double MinCooldownMultiplier = -0.9;

    /// <summary>
    /// Amplifies the abilities of a model made from tier 5, for <paramref name="tier"/>
    /// </summary>
    /// <returns>How many actions were changed</returns>
    public static int Amplify(BloonModel model, int tier)
    {
        if (tier <= TierMath.VanillaTiers) return 0;

        var elite = model.id.Contains("Elite");
        var changed = 0;
        foreach (var behaviour in model.behaviors)
        {
            if (behaviour.Is<SpawnBloonsActionModel>(out var spawn)) changed += AmplifySpawn(spawn, tier);
            else if (behaviour.Is<StunTowersInRadiusActionModel>(out var stun))
            {
                stun.stunDuration = (float) TierMath.StepAbove5(stun.stunDuration, 3, tier);
                stun.radius = (float) TierMath.StepAbove5(stun.radius, 5, tier);
                changed++;
            }
            else if (behaviour.Is<FireballActionModel>(out var fireball))
            {
                fireball.stunDuration = (float) TierMath.StepAbove5(fireball.stunDuration, 0.5, tier);
                changed++;
            }
            else if (behaviour.Is<AbilityCooldownZoneModel>(out var zone))
            {
                zone.multiplier = (float) TierMath.StepAbove5(zone.multiplier, -0.05, tier, MinCooldownMultiplier, 0);
                changed++;
            }
            else if (behaviour.Is<SpawnBloonsUntilArmourBreaksActionModel>(out var rocks))
            {
                rocks.initialSpawnPackSize = (int) Math.Round(TierMath.GrowAbove5(rocks.initialSpawnPackSize, 1.35, tier));
                rocks.timeBetweenSpawns = (float) TierMath.StepAbove5(rocks.timeBetweenSpawns, -0.25, tier, MinRockInterval);
                changed++;
            }
            else if (behaviour.Is<GenerateArmourActionModel>(out var armour))
            {
                armour.amount = (float) (armour.amount * TierMath.ExtraTierFactor(tier));
                changed++;
            }
            else if (behaviour.Is<DamageReductionModel>(out var reduction) && elite)
            {
                reduction.amount = (float) TierMath.StepAbove5(reduction.amount, 1, tier);
                changed++;
            }
            else if (behaviour.Is<GenerateShieldActionModel>(out var shield))
            {
                shield.amount = (float) (shield.amount * TierMath.ExtraTierFactor(tier));
                changed++;
            }
            else if (behaviour.Is<PhayzeBehaviorModel>(out var phayze))
            {
                phayze.shieldSpeedBoost = (float) TierMath.StepAbove5(phayze.shieldSpeedBoost, 0.05, tier);
                changed++;
            }
            else if (behaviour.Is<LychBossSuperScriptModel>(out var lych))
            {
                var factor = TierMath.ExtraTierFactor(tier);
                lych.tombstoneHealthOverride = (int) Math.Round(lych.tombstoneHealthOverride * factor);
                lych.tombstoneBfbHealthOverride = (int) Math.Round(lych.tombstoneBfbHealthOverride * factor);
                lych.tombstoneMoabHealthOverride = (int) Math.Round(lych.tombstoneMoabHealthOverride * factor);
                lych.tombstoneZomgHealthOverride = (int) Math.Round(lych.tombstoneZomgHealthOverride * factor);
                lych.tombstoneInterval = (float) TierMath.GrowAbove5(lych.tombstoneInterval, 0.9, tier, MinTombstoneInterval);
                if (elite) lych.tombstoneSpawnSpeedModifier = (float) TierMath.StepAbove5(lych.tombstoneSpawnSpeedModifier, 0.3, tier);
                changed++;
            }
        }

        return changed;
    }

    private static int AmplifySpawn(SpawnBloonsActionModel spawn, int tier)
    {
        if (spawn.bossName == Bloonarius && spawn.actionId == StrongSpawn)
        {
            spawn.spawnCount = TierMath.StrongSpawnCount(spawn.spawnCount, tier);
            if (spawn.spawnCount > 1) spawn.spawnOverTime = Math.Max(spawn.spawnOverTime, MinSpawnInterval);
            return 1;
        }

        if (spawn.bossName is Bloonarius or Diamondback)
        {
            spawn.spawnCount = TierMath.WeakSpawnCount(spawn.spawnCount, tier);
            return 1;
        }

        return 0;
    }
}
