using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Patches;

/// <summary>
/// Brings a tier the game skipped (<see cref="TierMath.MissedTier"/>) on the next round that starts. Checked after the
/// game's own round start, which spawns a tier on its round or ends the game when the tier before isn't defeated.
/// </summary>
[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.OnRoundStart))]
internal static class BossBloonManager_OnRoundStart
{
    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance, int spawnedRound)
    {
        if (!CustomBossState.IsActive || CustomBossState.AllTiersDefeated) return;
        var sim = __instance.sim;
        if (sim == null || sim.GameOver || sim.gameWon || __instance.spawnRounds == null) return;

        var boss = __instance.CurrentBoss;
        // The game's rounds count from 0, the player's from 1
        var rounds = __instance.spawnRounds.Select(round => round + 1).ToArray();
        var tier = TierMath.MissedTier(rounds, __instance.currentBossTier, CustomBossState.HighestDefeatedTier,
            spawnedRound + 1, boss != null && !boss.IsDestroyed);
        if (tier is not { } missed) return;

        ModHelper.Msg<CustomBossChallenge>(
            $"Tier {missed} did not come on round {rounds[missed - 1]}: it comes now, on round {spawnedRound + 1}");
        __instance.SpawnBoss(missed, false);
    }
}
