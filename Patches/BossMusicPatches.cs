using CustomBossChallenge.Visuals;
using HarmonyLib;
using Il2Cpp;

namespace CustomBossChallenge.Patches;

/// <summary>
/// The game finds the music of the boss that arrives by its type, which for a boss of a mod is its host's: a boss with music of its own
/// gets that instead (<see cref="BossMusic"/>), each time the game starts a boss track
/// </summary>
[HarmonyPatch(typeof(InGameMusicFactory), nameof(InGameMusicFactory.PlayNewTrack))]
[OptionalPatch]
internal static class InGameMusicFactory_PlayNewTrack
{
    [HarmonyPostfix]
    internal static void Postfix(InGameMusicFactory __instance, bool __0)
    {
        if (__0) BossMusic.Started(__instance);
    }
}
