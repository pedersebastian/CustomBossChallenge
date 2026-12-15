using System;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;

namespace CustomBossChallenge.Config;

/// <summary>
/// Makes the abilities of the extra tiers (6-10) stronger than tier 5's (#467). So far that is Bloonarius: its
/// strongest attack (at the second skull) spawns two more BADs per tier, and its other attacks spawn more bloons.
/// <br/>
/// Only the cloned tier's own actions are changed, never the shared tier 5 model, and the numbers always start from
/// tier 5's, so making a tier again gives the same result.
/// </summary>
public static class TierAbilities
{
    private const string Bloonarius = "Bloonarius";
    private const string StrongSpawn = "StrongSpawn";

    /// <summary>
    /// Bloons spawned one after another closer than this would lie on top of each other
    /// </summary>
    private const float MinSpawnInterval = 0.4f;

    /// <summary>
    /// Amplifies the abilities of a model made from tier 5, for <paramref name="tier"/>
    /// </summary>
    /// <returns>How many actions were changed</returns>
    public static int Amplify(BloonModel model, int tier)
    {
        if (tier <= TierMath.VanillaTiers) return 0;

        var changed = 0;
        foreach (var behaviour in model.behaviors)
        {
            if (!behaviour.Is<SpawnBloonsActionModel>(out var spawn) || spawn.bossName != Bloonarius) continue;

            if (spawn.actionId == StrongSpawn)
            {
                spawn.spawnCount = TierMath.StrongSpawnCount(spawn.spawnCount, tier);
                if (spawn.spawnCount > 1) spawn.spawnOverTime = Math.Max(spawn.spawnOverTime, MinSpawnInterval);
            }
            else
            {
                spawn.spawnCount = TierMath.WeakSpawnCount(spawn.spawnCount, tier);
            }

            changed++;
        }

        return changed;
    }
}
