using CustomBossChallenge.Api;
using HarmonyLib;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Towers.Behaviors;
using Il2CppAssets.Scripts.Models.Towers.Projectiles.Behaviors;

namespace CustomBossChallenge.Patches;

/// <summary>
/// The only slows of a tower that the game's bosses heed are the Ice Monkey paragon's: its cold zone, and the freeze of its eclipse.
/// Both change the boss's model, and that is refused for a mod boss that says <see cref="ModCustomBoss.IgnoresSlows"/>. Whether
/// the bloon is a boss is asked first, as every bloon a tower slows comes here.
/// </summary>
internal static class BossSlows
{
    /// <summary>How many slows came to nothing, for tests</summary>
    internal static int Refused { get; private set; }

    internal static bool Refuse(Model model)
    {
        if (model.TryCast<BloonModel>() is not {isBoss: true} boss || !BossHooks.IgnoresSlows(boss)) return false;
        Refused++;
        return true;
    }
}

[OptionalPatch]
[HarmonyPatch(typeof(SlowBloonsZoneModel.Mutator), nameof(SlowBloonsZoneModel.Mutator.Mutate))]
internal static class SlowBloonsZone_Mutate
{
    [HarmonyPrefix]
    internal static bool Prefix(Model model, ref bool __result)
    {
        if (!BossSlows.Refuse(model)) return true;
        __result = false;
        return false;
    }
}

[OptionalPatch]
[HarmonyPatch(typeof(FreezeModel.Mutator), nameof(FreezeModel.Mutator.Mutate))]
internal static class Freeze_Mutate
{
    [HarmonyPrefix]
    internal static bool Prefix(Model model, ref bool __result)
    {
        if (!BossSlows.Refuse(model)) return true;
        __result = false;
        return false;
    }
}
