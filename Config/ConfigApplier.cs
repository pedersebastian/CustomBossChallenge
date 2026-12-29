using System;
using System.Linq;
using Il2CppAssets.Scripts.Models.ServerEvents;

namespace CustomBossChallenge.Config;

/// <summary>
/// Turns the Challenge Editor's model into the model a custom Boss Challenge is played with
/// </summary>
public static class ConfigApplier
{
    /// <summary>
    /// Appended to the challenge name to recognise custom challenges, even after a restart
    /// </summary>
    public const string Marker = " (Custom)";

    /// <summary>
    /// The lowest boss speed/health multiplier allowed
    /// </summary>
    public const float MinMultiplier = 0.01f;

    /// <summary>
    /// Ordinal: a culture's rules aren't needed for the marker, and this runs several times a frame (#183)
    /// </summary>
    public static bool IsMarked(DailyChallengeModel? dcm) => dcm?.name?.EndsWith(Marker, StringComparison.Ordinal) == true;

    /// <summary>
    /// Returns a prepared clone of <paramref name="editorDcm"/>; the editor's own model is left untouched
    /// </summary>
    public static DailyChallengeModel Prepare(DailyChallengeModel editorDcm, BossOptions options)
    {
        var dcm = editorDcm.Clone();

        var modifiers = dcm.bloonModifiers ??= new BloonModifiers();
        var health = modifiers.healthMultipliers ??= new BloonHealthMultipliers();
        modifiers.bossSpeedMultiplier = Math.Max(modifiers.bossSpeedMultiplier, MinMultiplier);
        health.boss = Math.Max(health.boss, MinMultiplier);

        dcm.chalType = ChallengeType.BossChallenge;

        // Tiers spawning on or after the end round never count: with the default end round (60 on medium) only the
        // first tier would be played. Like the weekly events, the last tier always gets 20 rounds to be beaten.
        var rules = dcm.startRules ??= new StartRules();
        rules.endRound = TierMath.EndRound(options.EffectiveSpawnRounds);

        // Starting after the first tier's round skips it. Play refuses such a start round; this is the backstop for
        // any other way in, with the same rule as Play (#232). The default start of a mode like CHIMPS can be after it too.
        foreach (var earlier in new[] {-1, options.EffectiveSpawnRounds[0]})
        {
            if (TierMath.SkipsFirstTier(TierMath.StartRound(rules.round, dcm.mode, dcm.difficulty), options.EffectiveSpawnRounds)) rules.round = earlier;
        }

        // Custom games never overwrite the player's Boss Challenge save and are never treated as a custom map
        dcm.disableSaves = true;

        // CHIMPS has no selling, but in a challenge the game only turns it off for the challenge's own Disable Selling
        // and otherwise lets towers be sold for $0. Custom boss games play CHIMPS like the game's own CHIMPS.
        if (dcm.mode == BossOptions.ChimpsMode) dcm.disableSelling = true;
        dcm.customMapModel = null;
        ClearRoundSetChoice(dcm);

        // The game merges the boss's own round set over the default rounds, like in the boss events (#80);
        // CustomBossChallenge.OnNewGameModel then moves them to the tiers' Spawn Rounds. The game doesn't have the
        // CHIMPS events' set (#139) or a mod boss's own (#371): BossEventRounds puts those in instead. Apopalypse keeps its own random rounds (#354).
        var eventSet = options.BaseEventRoundSetIn(dcm.mode);
        if (options.UsesBossEventRoundsIn(dcm.mode) && !BossOptions.IsModRoundSet(eventSet))
        {
            var roundSets = dcm.roundSets ??= new Il2CppSystem.Collections.Generic.List<string>();
            if (!roundSets.Contains(eventSet)) roundSets.Add(eventSet);
        }

        if (!IsMarked(dcm))
        {
            var name = string.IsNullOrWhiteSpace(dcm.name) ? Creator.BossMode.DefaultName(options) : dcm.name;
            dcm.name = name + Marker;
        }

        return dcm;
    }

    /// <summary>
    /// Turns a model <see cref="Prepare"/> made back into a setup for the Boss Creator: without the marker and the
    /// game-only values, so saving or sharing it gives the same setup the game was started with
    /// </summary>
    public static DailyChallengeModel Unprepare(DailyChallengeModel prepared)
    {
        var dcm = prepared.Clone();
        var defaults = DailyChallengeModel.CreateDefaultEditorModel();
        if (IsMarked(dcm)) dcm.name = dcm.name[..^Marker.Length];
        dcm.chalType = defaults.chalType;
        dcm.disableSaves = defaults.disableSaves;
        if (dcm.startRules != null) dcm.startRules.endRound = defaults.startRules.endRound;

        // Prepare turns selling off in CHIMPS, where Disable Selling changes nothing: the setup gets the editor's own
        // value back, so it doesn't stay on when the player picks another mode
        if (dcm.mode == BossOptions.ChimpsMode) dcm.disableSelling = defaults.disableSelling;

        // Boss Event Rounds is a boss option, not a round set of the challenge
        foreach (var boss in Enum.GetValues<Il2CppAssets.Scripts.Data.Boss.BossType>())
        {
            dcm.roundSets?.Remove(BossOptions.BossEventRoundSet(boss));
        }
        return dcm;
    }

    /// <summary>
    /// Takes away the game's Round Set choice (December 2026), which the Boss Creator hides: it replaces the round set
    /// the boss event rounds go into, and a share code can't hold it. Picking round sets is #360. The game keeps the
    /// choice in <see cref="DailyChallengeModel.roundSetRootId"/> and also puts the set in
    /// <see cref="DailyChallengeModel.roundSets"/>, where it plays even without the id; the only sets a boss game has
    /// there are the bosses' own event sets that <see cref="Prepare"/> adds.
    /// </summary>
    public static void ClearRoundSetChoice(DailyChallengeModel dcm)
    {
        dcm.roundSetRootId = null;
        dcm.roundSetModId = null;
        if (dcm.roundSets == null) return;
        var bossSets = Enum.GetValues<Il2CppAssets.Scripts.Data.Boss.BossType>().Select(BossOptions.BossEventRoundSet).ToHashSet();
        for (var i = dcm.roundSets.Count - 1; i >= 0; i--)
        {
            if (!bossSets.Contains(dcm.roundSets[i])) dcm.roundSets.RemoveAt(i);
        }
    }

    /// <summary>
    /// Converts a whole percentage into a multiplier, never going below <see cref="MinMultiplier"/>
    /// </summary>
    public static float Multiplier(int percent) => Math.Max(percent / 100f, MinMultiplier);
}
