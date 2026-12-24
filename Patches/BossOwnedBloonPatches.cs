using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using HarmonyLib;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Patches;

/// <summary>
/// A bloon a mod boss owns (<see cref="ModCustomBoss.OwnedBloonIds"/>) that leaks is the boss's to deal with (#370): its
/// <c>OnOwnedBloonLeaked</c> may take cash instead of lives. The game still takes what the bloons inside would cost (a
/// MOAB's four Ceramics, whatever the model's own leak damage says), so the lives are held up while the bloon leaks, so
/// it can't end the game, and put back after. Only when the boss says it dealt with the leak. A match with no owned
/// bloons does nothing here.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(Bloon), nameof(Bloon.Leaked))]
internal static class Bloon_Leaked
{
    /// <summary>More than any leak can take</summary>
    private const double Cushion = 1e9;

    [HarmonyPrefix]
    internal static void Prefix(Bloon __instance, out double __state)
    {
        __state = -1;
        if (!BossHooks.HasOwned || !BossHooks.IsOwned(__instance.bloonModel?.id) || InGame.instance == null) return;
        if (!BossHooks.OwnedLeaked(__instance)) return;

        __state = InGame.instance.GetHealth();
        InGame.instance.SetHealth(__state + Cushion);
    }

    /// <summary>A finalizer, not a postfix: it runs also when the leak throws, so the cushion never stays (#423)</summary>
    [HarmonyFinalizer]
    internal static void Finalizer(double __state)
    {
        if (__state >= 0 && InGame.instance != null) InGame.instance.SetHealth(__state);
    }
}

/// <summary>
/// The bloons a mod boss owns don't get the boss skin the game dresses the bloons a boss sends in (#370): it is the host's,
/// and an owned bloon has a look of its own. AddMutator is called a lot, so a match with no owned bloons returns at once.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(Bloon), nameof(Bloon.AddMutator))]
internal static class Bloon_AddMutator_OwnedBloons
{
    [HarmonyPrefix]
    internal static bool Prefix(Bloon __instance, Il2CppAssets.Scripts.Simulation.Objects.BehaviorMutator mutator)
    {
        if (!BossHooks.HasOwned) return true;
        return !(mutator?.id == BossHooks.BossSkinMutator && BossHooks.IsOwned(__instance.bloonModel?.id));
    }
}

/// <summary>
/// Bloons in the boss's skin that are on the map when a round is saved are dressed again when it is loaded, after a retry or
/// in a continued game, by the name of the match's boss. The game has no skin for a mod boss and threw for each of them
/// (#522), so they get its host's, as when the boss sent them. Only bloons in a boss's skin come here.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(AddBossSkinMutator), nameof(AddBossSkinMutator.Mutate))]
internal static class AddBossSkinMutator_Mutate
{
    [HarmonyPrefix]
    internal static void Prefix(AddBossSkinMutator __instance)
    {
        if (BossRegistry.Default.HostNameOf(__instance.bossName) is { } host) __instance.bossName = host;
    }
}
