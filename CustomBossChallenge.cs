global using BTD_Mod_Helper.Extensions;
global using CustomBossChallenge.Api.Testing;
using System;
using MelonLoader;
using BTD_Mod_Helper;
using CustomBossChallenge;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

[assembly: MelonInfo(typeof(CustomBossChallenge.CustomBossChallenge), ModHelperData.Name, ModHelperData.Version, ModHelperData.RepoOwner)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]

namespace CustomBossChallenge;

public class CustomBossChallenge : BloonsTD6Mod
{
    public override void OnApplicationStart()
    {
        ModHelper.Msg<CustomBossChallenge>("CustomBossChallenge loaded!");
        // Before anything of the mod writes to its folder: a fresh install has none (#264)
        Menus.WhatsNew.OnGameStart(System.IO.Directory.Exists(Persistence.WhatsNewStore.ModFolder));
    }

    /// <summary>
    /// All patches are applied by now; a missing one is logged right away, not only when the Boss Creator is clicked,
    /// and so are other mods' patches on the guards
    /// </summary>
    public override void OnMainMenu()
    {
        _ = Patches.PatchCheck.AllInPlace;
        // Back at the main menu no match is on: the bosses of the last one are told it is over
        Api.BossHooks.EndMatch();
        Api.BossLooks.LeaveMatch();
        Guarded("unfinished game", CustomBossRetries.KeepTimePlayed);
        CustomBossRetries.UseOwnStore();
        Menus.LanguageText.ListenForLanguage();
        Patches.ConflictReport.LogOnce();
        Visuals.TierLookApplier.Prepare();
        Visuals.BossMapRings.Prepare();
        Visuals.TowerMarks.Prepare();
        Api.BossApi.Discover();
        Api.BossApi.AddModels(Il2CppAssets.Scripts.Unity.Game.instance.model);
        // Loading from a bundle during a match crashes the game; at the main menu it works, like TierGlow's shader. The mod
        // bosses load what they need now (#372).
        Api.BossLooks.MainMenu();
        Guarded("boss models", Visuals.BodyModels.Prepare);
        Visuals.BodyPortraits.Prepare();
        Visuals.MysteryMapFx.Load();
        Persistence.PastEvents.Start();
    }

    /// <summary>After the game's own update: a body that came in it is painted before it is drawn, and a model is where the boss is now</summary>
    public override void OnLateUpdate()
    {
        Guarded("boss colours", Visuals.BodyPainter.Update);
        Guarded("boss models", Visuals.BodyModels.Update);
    }

    public override void OnUpdate()
    {
        // Each part on its own, so one that throws doesn't stop the others for the rest of the match (#112)
        Guarded("main menu button", Menus.MainMenuButton.UpdatePosition);
        Guarded("Boss Creator keys", Menus.BossCreatorKeys.Update);
        Guarded("past events", Persistence.PastEvents.Update);
        // First, as the look of tiers 6 to 10 copies the body's texture; and again before the frame is drawn, below
        Guarded("boss colours", Visuals.BodyPainter.Update);
        Guarded("tier look", Visuals.TierLookApplier.Update);
        Guarded("boss panel", () =>
        {
            FailNextUpdate?.Invoke();
            Visuals.BossHud.Update();
        });
        Guarded("ranked timer", () => Visuals.RankedHud.Update());
        Guarded("run statistics", CustomBossRun.Update);
        Guarded("boss pace", () => Visuals.PaceHud.Update());
        Guarded("boss looks", Api.BossLooks.Update);
        Guarded("announcements", Visuals.Announcer.Update);
        Guarded("boss panels", Visuals.BossPanels.Update);
        Guarded("boss rings", Visuals.BossMapRings.Update);
        Guarded("boss tower marks", Visuals.TowerMarks.Update);
        Guarded("screen glow", Visuals.ScreenGlow.Update);
        Guarded("mystery map effects", Visuals.MysteryMapFx.Update);
        if (Time.realtimeSinceStartup >= nextPresentationCheck)
        {
            nextPresentationCheck = Time.realtimeSinceStartup + Visuals.BossPresentation.CheckInterval;
            Guarded("map effects", Patches.MixedBosses.KeepPresentation);
        }
    }

    private float nextPresentationCheck;

    /// <summary>
    /// Plays only the tiers the game has models for (see <see cref="CustomBossState.LimitTiers"/>), and ends the
    /// match after the last of them instead of after the tiers it lacks (#112)
    /// </summary>
    /// <returns>The options the game is now played with</returns>
    internal static BossOptions LimitTiers(GameModel model, int tiers)
    {
        var before = CustomBossState.ActiveOptions ?? new BossOptions();
        var after = CustomBossState.LimitTiers(tiers);
        var shift = TierMath.EndRound(after.EffectiveSpawnRounds) - TierMath.EndRound(before.EffectiveSpawnRounds);
        if (shift == 0) return after;

        model.endRound += shift;
        var rules = InGameData.CurrentGame?.dcModel?.startRules;
        if (rules != null) rules.endRound += shift;
        return after;
    }

    /// <summary>
    /// The parts of <see cref="OnUpdate"/> that threw this session, so each is logged once and not every frame
    /// </summary>
    internal static readonly System.Collections.Generic.HashSet<string> FailedUpdates = new();

    /// <summary>
    /// Tests only: runs before the boss panel's update, to make it throw
    /// </summary>
    internal static Action? FailNextUpdate { get; set; }

    private static void Guarded(string part, Action update)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            update();
        }
        catch (Exception e)
        {
            if (FailedUpdates.Add(part)) ModHelper.Warning<CustomBossChallenge>($"The {part} update failed: {e}");
        }
        finally
        {
            UpdateTicks[part] = (UpdateTicks.TryGetValue(part, out var ticks) ? ticks : 0) +
                                System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }
    }

    /// <summary>
    /// How long each part of <see cref="OnUpdate"/> has taken, in <see cref="System.Diagnostics.Stopwatch"/> ticks, for
    /// the tests that measure what the mod costs a frame (the cost tests)
    /// </summary>
    internal static readonly System.Collections.Generic.Dictionary<string, long> UpdateTicks = new();

    public override void OnBloonCreated(Il2CppAssets.Scripts.Simulation.Bloons.Bloon bloon)
    {
        Api.OwnedBloons.Created(bloon);
        Api.BloonSpeeds.Created(bloon);
    }

    public override void OnNewGameModel(GameModel result)
    {
        if (!CustomBossState.IsActive) return;

        CustomBossState.OnMatchStart();
        var options = CustomBossState.ActiveOptions!;
        Api.BossApi.AddModels(result);
        var tiers = ExtraTiers.Add(result, options);
        // All Camo, All Regrow and All Fortified also for the bloons the bosses spawn, extra tiers included (#90)
        var spawned = SpawnedBloonModifiers.Apply(result, InGameData.CurrentGame?.dcModel?.bloonModifiers);

        // If a game update removed boss models, play the tiers that exist instead of failing when one is missing
        var available = ExtraTiers.AvailableTiers(result, options);
        if (available == 0)
        {
            // Not even tier 1 exists, so there is no boss to give custom tiers to; Play refuses this, a restart doesn't
            ModHelper.Warning<CustomBossChallenge>($"No model for {options.BossId(1)}, the boss options can't be applied");
            return;
        }

        if (available < TierMath.ClampTiers(options.Tiers))
        {
            ModHelper.Warning<CustomBossChallenge>(
                $"No model for {options.BossId(available + 1)}, playing {available} tiers instead of {options.Tiers}");
            options = LimitTiers(result, available);
        }

        // The game multiplies the tiers by Boss Health after this, so their health must leave room for it. Without the
        // challenge, assume the highest Boss Health.
        var bossHealth = InGameData.CurrentGame?.dcModel?.bloonModifiers?.healthMultipliers?.boss ?? ChallengeLimits.MaxBossHealth;
        var scaled = TierScaling.Apply(result, options, bossHealth);
        var skulls = options.Mixed ? SkullModifier.ApplyTiers(result, options) : SkullModifier.Apply(result, options.SkullPercents);
        result.bossSpawnRounds = new Il2CppStructArray<int>(options.GameSpawnRounds);
        var mode = InGameData.CurrentGame?.dcModel?.mode;
        var eventRounds = options.UsesBossEventRoundsIn(mode) ? BossEventRounds.Apply(result, options, mode)
            : BossOptions.HasRandomRounds(mode) ? $"off, {mode} plays its own random rounds" : "off";
        Patches.MixedBosses.SetType(result, options, 1);
        var bossData = InGameData.CurrentGame?.bossData;
        if (bossData != null) bossData.spawnRounds = new Il2CppStructArray<int>(options.GameSpawnRounds);
        // Last, so nothing of this mod's is written over what a boss changes
        Api.BossHooks.ChangeMatchModel(result, options);

        ModHelper.Msg<CustomBossChallenge>(
            $"Custom {options.BossId(options.Tiers)}: added {tiers} extra tiers, scaled {scaled} tiers " +
            $"(speed {options.SpeedPerTier:+0;-0} %, health {options.HealthPerTier:+0;-0} % per tier), changed skulls of {skulls} boss models, " +
            $"spawn rounds {TierMath.FormatRounds(options.EffectiveSpawnRounds)}, boss event rounds {eventRounds}, " +
            $"modified {spawned} bloons the bosses spawn");
    }
}
