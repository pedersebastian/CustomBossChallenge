using System;
using System.Collections.Generic;
using CustomBossChallenge.Menus;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Utils;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace CustomBossChallenge.Patches;

/// <summary>
/// The boss manager tracks a completion time per tier in an array that always has 5 entries. With more than 5 tiers
/// it would index past the end every frame once tier 6 spawns, so the array is grown to the number of tiers.
/// <br/>
/// The number of tiers itself comes from the length of the spawn rounds, and the game already ends in victory when
/// the last of them is defeated.
/// </summary>
internal static class BossTierPatches
{
    internal static void EnsureBossTimes(BossBloonManager manager)
    {
        var rounds = manager.spawnRounds;
        var times = manager.bossTimes;
        if (rounds == null || times == null || times.Length >= rounds.Length) return;

        var grown = new Il2CppReferenceArray<KonFuze>(rounds.Length);
        for (var i = 0; i < rounds.Length; i++)
        {
            grown[i] = i < times.Length ? times[i] : new KonFuze(0);
        }

        manager.bossTimes = grown;
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.Init))]
internal static class BossBloonManager_Init
{
    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance)
    {
        BossTierPatches.EnsureBossTimes(__instance);
        BossDeathPatches.Clear();
        MissedTiers.Reset();

        // The last match ends before anything of the new one starts, so its bosses' OnMatchEnd sees nothing of it (#423)
        Contained.Run("end of the match", __instance, static manager => Api.BossHooks.EndMatch(manager));
        // A restart makes a new simulation but reuses the game model, so this is where every match starts
        if (CustomBossState.IsActive) CustomBossState.OnMatchStart();
        Contained.Run("start of the match", __instance, Api.BossHooks.BeginMatch);
        Contained.Run("tier's boss", __instance, static manager => MixedBosses.Sync(manager));
        if (CustomBossState.IsActive && CustomBossChallenge.SetupFailed) Visuals.Announcer.Show(LanguageText.WrittenText(Texts.SetupNotApplied), 8);
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.MatchReady))]
internal static class BossBloonManager_MatchReady
{
    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance)
    {
        BossTierPatches.EnsureBossTimes(__instance);
        MixedBosses.Sync(__instance);
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.SetSaveMetaData))]
internal static class BossBloonManager_SetSaveMetaData
{
    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance) => MixedBosses.Sync(__instance);
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.SpawnBoss))]
internal static class BossBloonManager_SpawnBoss
{
    [HarmonyPrefix]
    internal static void Prefix(BossBloonManager __instance, int tier)
    {
        BossTierPatches.EnsureBossTimes(__instance);
        Contained.Run("tier's boss", (__instance, tier), static spawn => MixedBosses.BeforeSpawn(spawn.__instance, spawn.tier));
    }

    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance, int tier)
    {
        Contained.Run("tier's boss", (__instance, tier), static spawn => MixedBosses.AfterSpawn(spawn.__instance, spawn.tier));
        Contained.Run("run statistics", tier, CustomBossRun.Arrived);
        Contained.Run("boss's arrival", (__instance, tier), static spawn => Api.BossHooks.Spawned(spawn.__instance, spawn.tier));
    }
}

/// <summary>
/// A Boss Challenge set up from code is won as soon as the first boss is defeated. Custom games are only won once
/// the last chosen tier is defeated, so earlier victories are held back.
/// </summary>
internal static class BossVictoryPatches
{
    internal static void TrackDefeat(BossBloonManager manager, Il2CppSystem.Object? obj)
    {
        if (!CustomBossState.IsActive) return;

        var bloon = obj?.TryCast<Il2CppAssets.Scripts.Simulation.Bloons.Bloon>();
        var model = bloon?.bloonModel;
        if (model == null || !model.isBoss || model.isBossSegment) return;
        // The game takes one of its own bosses that got through away like a beaten one, once the game is lost: the tier isn't
        // beaten, so losing to the last boss keeps the free retries and the game to continue
        if (bloon!.health > 0 && manager.sim is {GameOver: true} && !Api.BossHooks.IsModBossModel(model.id)) return;
        var tier = Config.TierMath.TierOf(model.id);
        if (Api.BossHooks.IsModBossModel(model.id))
        {
            // The game also takes a mod boss away like this when it leaks, with health left: that is a loss, not a defeat
            // (#25, #370).
            if (bloon!.health > 0)
            {
                Contained.Run("boss's leak", () => Api.BossHooks.Leaked(manager, bloon, tier));
                return;
            }

            Contained.Run("boss's defeat", () => Api.BossHooks.Defeated(manager, bloon, tier));
        }

        // One that got through comes here too, with health left: for the statistics it wasn't beaten (#72)
        if (bloon!.health <= 0) Contained.Run("run statistics", tier, CustomBossRun.Beaten);
        CustomBossState.OnBossDefeated(tier);
        GuardVictory(manager);
        MissedTiers.BossDestroyed();
    }

    internal static void GuardVictory(BossBloonManager manager)
    {
        if (manager.checkForVictory && CustomBossState.IsActive && !CustomBossState.AllTiersDefeated)
        {
            manager.checkForVictory = false;
        }
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.BloonDestroyed))]
internal static class BossBloonManager_BloonDestroyed
{
    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance, Il2CppSystem.Object obj)
    {
        BossDeathPatches.Destroyed(obj);
        BossVictoryPatches.TrackDefeat(__instance, obj);
        Contained.Run("tier's boss", __instance, static manager => MixedBosses.Sync(manager, loaded: false));
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.Process))]
internal static class BossBloonManager_Process
{
    [HarmonyPrefix]
    internal static void Prefix(BossBloonManager __instance) => BossVictoryPatches.GuardVictory(__instance);

    [HarmonyPostfix]
    internal static void Postfix(BossBloonManager __instance)
    {
        Contained.Run("missed tiers", __instance, MissedTiers.Step);
        Contained.Run("boss hooks", __instance, Api.BossHooks.Tick);
    }
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.OnRoundEnd))]
internal static class BossBloonManager_OnRoundEnd
{
    [HarmonyPrefix]
    internal static void Prefix(BossBloonManager __instance) => BossVictoryPatches.GuardVictory(__instance);
}

/// <summary>
/// A beaten boss lies dying, invulnerable, for about a second, and the game holds its round open until it is gone.
/// Damage that ignores invulnerability starts the dying over, and the game holds the round once more each time, but
/// lets it go only once when the boss is gone. The round then never ends and the next tier never comes (#355). In
/// custom games a boss holds its round only once, however often it starts dying.
/// </summary>
internal static class BossDeathPatches
{
    private static readonly HashSet<IntPtr> Dying = [];

    /// <summary>Whether the game may hold the round for this boss: only the first time it starts dying</summary>
    internal static bool StartedDying(Bloon? bloon) =>
        bloon == null || !CustomBossState.IsActive || Dying.Add(bloon.Pointer);

    internal static void Destroyed(Il2CppSystem.Object? obj)
    {
        if (obj != null) Dying.Remove(obj.Pointer);
    }

    internal static void Clear() => Dying.Clear();
}

[HarmonyPatch(typeof(BossBloonManager), nameof(BossBloonManager.BloonStartedDeathAnim))]
internal static class BossBloonManager_BloonStartedDeathAnim
{
    [HarmonyPrefix]
    internal static bool Prefix(Bloon bloon) => BossDeathPatches.StartedDying(bloon);
}
