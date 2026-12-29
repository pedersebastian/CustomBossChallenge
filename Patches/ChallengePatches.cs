using System;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using HarmonyLib;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.Player;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Utils;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine.UI;

namespace CustomBossChallenge.Patches;

/// <summary>
/// Backstop for every Boss Challenge setup: custom games are forced unranked and never saved
/// </summary>
[HarmonyPatch(typeof(InGameData), nameof(InGameData.SetupBossChallenge))]
[GuardPatch]
internal static class InGameData_SetupBossChallenge
{
    /// <summary>
    /// Runs after other mods' prefixes, which may change every boss challenge before it starts (e.g. Custom Boss
    /// Modifiers sets speed, health, lives, cash and rounds from its own settings). A Boss Creator game is played
    /// with the Boss Creator's rules, so the challenge is put back the way it arrived.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    internal static void Prefix(InGameData __instance, ref bool isRanked, ref DailyChallengeModel dcm, ref BossType bossType, ref bool isElite)
    {
        var arrived = InGameData_SetupBossChallenge_Arrived.Take();
        var coop = __instance.selectedCoopMode || __instance.selectedCouchMode;
        if (!CustomBossState.OnSetupBossChallenge(dcm, coop)) return;

        // The boss and Elite too: a plain setup with Elite flipped asks for ids this mod never built (Phayze6), and the
        // match throws every frame (#479). Mixed and mod boss setups set the type before every spawn, but a plain one doesn't.
        if (arrived != null && (arrived.Json != Persistence.DcmJson.Serialize(dcm) || arrived.Boss != bossType || arrived.Elite != isElite))
        {
            ModHelper.Msg<CustomBossChallenge>("Another mod changed the custom challenge before it started, playing it with the Boss Creator's rules");
            dcm = arrived.Dcm;
            bossType = arrived.Boss;
            isElite = arrived.Elite;
        }

        if (isRanked)
        {
            ModHelper.Msg<CustomBossChallenge>("Custom Boss Challenges are always unranked, disabling ranked mode");
            isRanked = false;
        }
    }

    [HarmonyPostfix]
    internal static void Postfix(InGameData __instance)
    {
        // Saves are already disabled through dcm.disableSaves, which InGameData.disableSaves reads from
        if (CustomBossState.ActiveOptions == null) return;

        if (__instance.bossData != null)
        {
            __instance.bossData.bossRankedMode = false;
            __instance.bossData.spawnRounds =
                new Il2CppStructArray<int>(CustomBossState.ActiveOptions.GameSpawnRounds);
        }
    }
}

/// <summary>
/// A copy of a custom challenge as it arrives at the setup, before other mods' prefixes can change it, for
/// <see cref="InGameData_SetupBossChallenge"/> to put back. Without it, those mods' changes stay.
/// </summary>
[OptionalPatch]
[HarmonyPatch(typeof(InGameData), nameof(InGameData.SetupBossChallenge))]
internal static class InGameData_SetupBossChallenge_Arrived
{
    internal sealed record Copy(DailyChallengeModel Dcm, string Json, BossType Boss, bool Elite);

    private static Copy? arrived;

    internal static Copy? Take()
    {
        var copy = arrived;
        arrived = null;
        return copy;
    }

    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    internal static void Prefix(DailyChallengeModel dcm, BossType bossType, bool isElite)
    {
        arrived = ConfigApplier.IsMarked(dcm) ? new Copy(dcm.Clone(), Persistence.DcmJson.Serialize(dcm), bossType, isElite) : null;
    }
}

/// <summary>
/// The defeat screen says every tier has 20 rounds; custom games tell the rounds their tiers really had, and show a die
/// for a boss Random picked that hasn't arrived yet (#283)
/// </summary>
[HarmonyPatch(typeof(BossDefeatScreen), nameof(BossDefeatScreen.Open))]
internal static class BossDefeatScreen_Open
{
    [HarmonyPostfix]
    internal static void Postfix(BossDefeatScreen __instance)
    {
        // First, as the screen is reused by games outside the mod, which must not keep the die's Elite glow
        Visuals.BossHud.ShowDefeatPortrait(__instance);

        var options = CustomBossState.ActiveOptions;
        if (!CustomBossState.IsActive || options == null || InGame.instance?.bridge == null) return;

        var rounds = options.EffectiveSpawnRounds;
        var lostRound = LostRound;
        var (tier, between) = TierMath.TimeLimit(rounds, lostRound);
        __instance.ranOutOfTimeSubTxt.text = TierMath.EvenlySpaced(rounds)
            ? Texts.OutOfTimeEachTier.T(between)
            : Texts.OutOfTimeTier.T(tier, between);

        ShowRetries(__instance, rounds, lostRound);
        Visuals.ModBossScreens.Defeat(__instance);
    }

    /// <summary>
    /// The game's retry buttons need its map saves, which custom games don't write; they use the mod's own
    /// snapshots instead and cost nothing
    /// </summary>
    private static void ShowRetries(BossDefeatScreen screen, int[] spawnRounds, int lostRound)
    {
        retrying = false;
        var canRetry = CustomBossRetries.HasLastRound(lostRound);
        screen.canRetry = canRetry;
        screen.retryMapSave = CustomBossRetries.SaveFor(lostRound);
        screen.retryButton.gameObject.SetActive(canRetry);
        screen.retryButton.interactable = canRetry;
        screen.retryCostTxt.text = Texts.Free.T();

        var checkpoint = CustomBossRetries.CheckpointRound(spawnRounds, lostRound);
        screen.canContinue = checkpoint != null;
        screen.continueMapSave = checkpoint == null ? null : CustomBossRetries.SaveFor(checkpoint.Value);
        screen.continueButton.gameObject.SetActive(checkpoint != null);
        screen.continueButton.interactable = checkpoint != null;
        screen.continueCostTxt.text = Texts.Free.T();
        if (checkpoint != null) screen.continueDescTxt.text = Texts.RetryFromRound.T(checkpoint.Value);

        OnClick(screen.retryButton, () => CustomBossRetries.RetryFrom(lostRound, true));
        OnClick(screen.continueButton, () =>
        {
            if (checkpoint != null) CustomBossRetries.RetryFrom(checkpoint.Value, false);
        });
    }

    /// <summary>
    /// The retry each wrapped button does now, by the button's instance id
    /// </summary>
    private static readonly System.Collections.Generic.Dictionary<int, Action> Retries = new();

    /// <summary>
    /// The click event each button got from <see cref="OnClick"/>, to see whether it still has it
    /// </summary>
    private static readonly System.Collections.Generic.Dictionary<int, IntPtr> Events = new();

    /// <summary>A retry was clicked: the screen is still there while the round loads, and a second click would count as one more</summary>
    private static bool retrying;

    /// <summary>
    /// How many times a button was wrapped, for the tests: once per button, however often the screen opens (#112)
    /// </summary>
    internal static int Wrapped { get; private set; }

    /// <summary>
    /// The game's own click handlers skip retrying without its map saves. The screen may be reused for a normal Boss
    /// Challenge later, so outside custom games the click still goes to the game's handlers. Each button is wrapped
    /// once; opening the screen again only changes which retry it does.
    /// </summary>
    private static void OnClick(Button button, Action retry)
    {
        var id = button.GetInstanceID();
        Retries[id] = retry;

        // Still wrapped, unless the game gave the button new handlers since
        if (Events.TryGetValue(id, out var wrapped) && button.onClick != null && button.onClick.Pointer == wrapped) return;

        Wrapped++;
        var original = button.onClick;
        button.onClick = new Button.ButtonClickedEvent();
        Events[id] = button.onClick.Pointer;
        button.onClick.AddListener(new Action(() =>
        {
            if (!CustomBossState.IsActive || !Retries.TryGetValue(id, out var current))
            {
                original?.Invoke();
                return;
            }

            if (retrying) return;
            retrying = true;
            current();
        }));
    }

    private static int LostRound => InGame.instance.bridge.GetCurrentRound() + 1;
}

/// <summary>
/// Custom games retry for free; backstops for anything else that asks what a retry costs
/// </summary>
[HarmonyPatch(typeof(BossDefeatScreen), nameof(BossDefeatScreen.GetRetryMmCost), new System.Type[0])]
[GuardPatch]
internal static class BossDefeatScreen_GetRetryMmCost
{
    [HarmonyPostfix]
    internal static void Postfix(ref KonFuze __result)
    {
        if (CustomBossState.IsActive) __result = new KonFuze(0);
    }
}

[HarmonyPatch(typeof(CheckpointDefeatScreen), nameof(CheckpointDefeatScreen.GetContinueMmCost))]
[GuardPatch]
internal static class CheckpointDefeatScreen_GetContinueMmCost
{
    [HarmonyPostfix]
    internal static void Postfix(ref KonFuze __result)
    {
        if (CustomBossState.IsActive) __result = new KonFuze(0);
    }
}

/// <summary>
/// Every completed round of a custom game is snapshotted for the defeat screen's retries
/// </summary>
[HarmonyPatch(typeof(InGame), nameof(InGame.RoundEnd))]
internal static class InGame_RoundEnd
{
    [HarmonyPostfix]
    internal static void Postfix(InGame __instance, int highestCompletedRound)
    {
        if (CustomBossState.IsActive) CustomBossRetries.OnRoundEnd(__instance, highestCompletedRound);
    }
}

[HarmonyPatch(typeof(InGame), nameof(InGame.RoundStart))]
internal static class InGame_RoundStart
{
    [HarmonyPostfix]
    internal static void Postfix()
    {
        if (CustomBossState.IsActive) Contained.Run("tier's boss", MixedBosses.OnRoundStart);
    }
}

[HarmonyPatch(typeof(InGame), nameof(InGame.RunRestart))]
internal static class InGame_RunRestart
{
    /// <summary>How often the game restarted a match this session, for the tests</summary>
    internal static int Calls { get; private set; }

    [HarmonyPrefix]
    internal static void Prefix()
    {
        Calls++;
        if (CustomBossState.IsActive) CustomBossState.OnRestart();
    }
}

/// <summary>
/// Custom games must never count towards the player's Boss Challenge records
/// </summary>
[HarmonyPatch(typeof(Btd6Player), nameof(Btd6Player.SetBossChallengeRecord))]
[GuardPatch]
internal static class Btd6Player_SetBossChallengeRecord
{
    /// <summary>Whether a boss record may be saved now</summary>
    internal static bool Allowed => !CustomBossState.IsActive;

    [HarmonyPrefix]
    internal static bool Prefix(BossType bossType, BossScoreComponents score)
    {
        if (Allowed) return true;

        ModHelper.Msg<CustomBossChallenge>($"Not saving a {bossType} record for a custom boss challenge");
        return false;
    }
}

/// <summary>
/// A custom game must never delete the player's own unfinished games. Starting a new Boss Challenge removes the
/// map save of the last one of that boss (e.g. "BCBloonarius"), and the profile is then saved without it: a custom
/// Bloonarius game threw away the player's unfinished normal Bloonarius Boss Challenge for good. Custom games are
/// never saved by the game (dcm.disableSaves), so there is nothing of theirs to remove either.
/// </summary>
[HarmonyPatch(typeof(ProfileModel), nameof(ProfileModel.RemoveSavedMap))]
[GuardPatch]
internal static class ProfileModel_RemoveSavedMap
{
    [HarmonyPrefix]
    internal static bool Prefix(string key, ref bool __result)
    {
        if (!CustomBossState.IsActive) return true;

        ModHelper.Msg<CustomBossChallenge>($"Keeping the player's map save {key}: a custom boss challenge doesn't replace it");
        __result = false;
        return false;
    }
}

/// <summary>
/// Custom games must not award boss tier progress, badges or event completion either
/// </summary>
[HarmonyPatch]
[GuardPatch]
internal static class Btd6Player_BossProgress
{
    internal static readonly string[] MethodNames =
    {
        nameof(Btd6Player.DefeatedBossTier),
        nameof(Btd6Player.CompleteBossEvent),
        nameof(Btd6Player.AddBossBadges),
        nameof(Btd6Player.BossEventBestRound)
    };

    /// <summary>
    /// A method a game update renamed or removed is skipped, so the others are still guarded; <see cref="PatchCheck"/>
    /// then keeps the Boss Creator closed
    /// </summary>
    [HarmonyTargetMethods]
    internal static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
        MethodNames.Select(name => PatchCheck.Target(typeof(Btd6Player), name)).Where(method => method != null)!;

    [HarmonyPrefix]
    internal static bool Prefix() => !CustomBossState.IsActive;
}
