using CustomBossChallenge.Api;
using BTD_Mod_Helper.Extensions;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Patches;

/// <summary>
/// The Ice Monkey paragon and the Sniper Monkey paragon make a boss skip what it does at its next skull. A mod boss that says
/// <see cref="ModCustomBoss.IgnoresSkullSkips"/> uses the skip up, as any boss does, but does everything all the same.
/// The game comes here only at a skull; the boss bar promises the skip before that, so with no other boss out it goes at once.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(HealthPercentTrigger), nameof(HealthPercentTrigger.Trigger))]
internal static class HealthPercentTrigger_Trigger
{
    /// <summary>How many skips came to nothing, for tests</summary>
    internal static int Refused { get; private set; }

    [HarmonyPrefix]
    internal static void Prefix(HealthPercentTrigger __instance)
    {
        if (BossHooks.IgnoresSkullSkips(__instance.bloon)) Refuse(__instance.Sim);
    }

    /// <summary>A frame with a boss that ignores skips on the map. One that another boss there can use waits for the skull.</summary>
    internal static void Step(BossBloonManager manager, Bloon own)
    {
        if (manager.sim is not ({blockNextBossSkull: true} or {blockNextBossSkullOverrideReset: true})) return;
        foreach (var bloon in Il2CppAssets.Scripts.Unity.UI_New.InGame.InGame.instance.GetBloons())
        {
            if (bloon.bloonModel is {isBoss: true} && bloon.Pointer != own.Pointer && !BossHooks.IgnoresSkullSkips(bloon)) return;
        }

        Refuse(manager.sim);
    }

    /// <summary>Takes away the skip that waits, and with it what the boss bar shows of it</summary>
    private static void Refuse(Simulation? sim)
    {
        if (sim is not ({blockNextBossSkull: true} or {blockNextBossSkullOverrideReset: true})) return;
        sim.blockNextBossSkull = sim.blockNextBossSkullOverrideReset = false;
        sim.towerBlockingNextBossSkull = null;
        Refused++;
    }
}
