using CustomBossChallenge.Visuals;
using HarmonyLib;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;

namespace CustomBossChallenge.Patches;

/// <summary>
/// The victory and defeat screens of a game with Random tiers offer a code with the bosses Random picked (#270), and those
/// of every custom game show how the run went (#72)
/// </summary>
[HarmonyPatch(typeof(BossVictoryScreen), nameof(BossVictoryScreen.Open))]
[OptionalPatch]
internal static class BossVictoryScreen_Open_Lineup
{
    [HarmonyPostfix]
    private static void Postfix(BossVictoryScreen __instance)
    {
        Contained.Run("button for the bosses", __instance, static screen => LineupButton.Show(screen));
        Contained.Run("statistics panel", __instance, static screen => RunStatsPanel.Show(screen));
    }
}

[HarmonyPatch(typeof(BossDefeatScreen), nameof(BossDefeatScreen.Open))]
[OptionalPatch]
internal static class BossDefeatScreen_Open_Lineup
{
    [HarmonyPostfix]
    private static void Postfix(BossDefeatScreen __instance)
    {
        Contained.Run("button for the bosses", __instance, static screen => LineupButton.Show(screen));
        Contained.Run("statistics panel", __instance, static screen => RunStatsPanel.Show(screen));
    }
}
