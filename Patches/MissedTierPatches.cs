using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Patches;

/// <summary>
/// Brings a tier the game skipped (<see cref="TierMath.MissedTier"/>). It is checked after the game's own round start,
/// which spawns a tier on its round or ends the game when the tier before isn't defeated, and once a boss is gone:
/// a tier whose round started while the tier before was still on the map then comes at once, on its own round.
/// </summary>
internal static class MissedTiers
{
    /// <summary>The last round whose start the game has handled, as it counts rounds (from 0); -1 before the first</summary>
    private static int startedRound = -1;

    /// <summary>A boss is gone, to be checked on the game's next step</summary>
    private static bool bossGone;

    internal static void Reset()
    {
        startedRound = -1;
        bossGone = false;
    }

    internal static void RoundStarted(BossBloonManager manager, int spawnedRound)
    {
        startedRound = spawnedRound;
        Check(manager);
    }

    internal static void BossDestroyed() => bossGone = true;

    internal static void Step(BossBloonManager manager)
    {
        if (!bossGone) return;
        // The boss is let go of after its destroyed event; until then a tier spawned would be a second boss
        var boss = manager.CurrentBoss;
        if (boss != null && !boss.IsDestroyed) return;
        bossGone = false;
        Check(manager);
    }

    private static void Check(BossBloonManager manager)
    {
        if (startedRound < 0 || !CustomBossState.IsActive || CustomBossState.AllTiersDefeated) return;
        var sim = manager.sim;
        if (sim == null || sim.GameOver || sim.gameWon || manager.spawnRounds == null) return;

        var boss = manager.CurrentBoss;
        // The game's rounds count from 0, the player's from 1
        var rounds = manager.spawnRounds.Select(round => round + 1).ToArray();
        var tier = TierMath.MissedTier(rounds, manager.currentBossTier, CustomBossState.HighestDefeatedTier,
            startedRound + 1, boss != null && !boss.IsDestroyed);
        if (tier is not { } missed) return;

        ModHelper.Msg<CustomBossChallenge>(
            $"Tier {missed} did not come on round {rounds[missed - 1]}: it comes now, on round {startedRound + 1}");
        manager.SpawnBoss(missed, false);
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.OnRoundStart))]
internal static class BossBloonManager_OnRoundStart
{
    /// <summary>
    /// Both before the round's boss comes, which InGame.RoundStart is too late for: the first round played is saved
    /// without its boss, so a retry goes back to before the round, and the first round after a retry ends the resuming, so
    /// its boss arrives as in any other round, with its banner
    /// </summary>
    [HarmonyPrefix]
    internal static void Prefix()
    {
        if (!CustomBossState.IsActive) return;
        if (InGame.instance is { } game) CustomBossRetries.OnRoundStarting(game);
        CustomBossState.OnRoundStart();
    }

    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance, int spawnedRound)
    {
        Contained.Run("missed tiers", (__instance, spawnedRound), static round => MissedTiers.RoundStarted(round.__instance, round.spawnedRound));
        Contained.Run("boss's rounds", __instance, Api.BossHooks.RoundStarted);
    }
}
