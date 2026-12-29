using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// One part of the mod's frame update that throws doesn't stop the others, and is logged once, not every frame (#112)
/// </summary>
public class UpdateGuardTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        // A part of the setup that can't be applied leaves the others in place, and the player is told
        var options = new BossOptions {Tiers = 2, TierBosses = "Lych,Vortex", SpawnRounds = "7, 9", HealthPerTier = 50};
        Contained.FailPart = "skulls";
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(CustomEditorDcm(), options));
        Contained.FailPart = null;
        Assert(CustomBossChallenge.SetupFailed, "The skulls failed");
        AssertEquals(string.Join(",", InGame.instance.bridge.Model.bossSpawnRounds), string.Join(",", options.GameSpawnRounds),
            "The spawn rounds are applied all the same");
        yield return WaitFor(() => UnityEngine.Object.FindObjectsOfType<Il2CppTMPro.TextMeshProUGUI>().Any(text =>
            text.name == Visuals.Announcer.TextName && text.Shows(Texts.SetupNotApplied.T())), "The player is told");

        // The boss arrives with everything that belongs to it when a part before it fails, and that part is logged once
        CustomBossChallenge.FailedUpdates.Clear();
        var heard = 0;
        void Listener(int tier) => heard++;
        Patches.MixedBosses.Spawned += Throwing;
        Patches.MixedBosses.Spawned += Listener;
        static void Throwing(int tier) => throw new InvalidOperationException("test");
        try
        {
            InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.SpawnBoss(1, false);
            AssertEquals(heard, 1, "The other listener hears of the boss");
            AssertEquals(CustomBossRun.Stats.Tiers.Count, 1, "The boss is in the statistics");
            AssertEquals(string.Join(", ", CustomBossChallenge.FailedUpdates), "listeners for a tier's boss", "What failed");
        }
        finally
        {
            Patches.MixedBosses.Spawned -= Throwing;
            Patches.MixedBosses.Spawned -= Listener;
        }

        CustomBossChallenge.FailedUpdates.Clear();
        var throws = 0;
        CustomBossChallenge.FailNextUpdate = () =>
        {
            throws++;
            throw new InvalidOperationException("test");
        };
        try
        {
            // Many frames: the part throws in every one, but is logged once
            yield return new WaitForSecondsRealtime(1.5f);
            Assert(throws > 10, $"The boss panel update ran in every frame: {throws}");
            AssertEquals(string.Join(", ", CustomBossChallenge.FailedUpdates), "boss panel", "Only the boss panel failed");
        }
        finally
        {
            CustomBossChallenge.FailNextUpdate = null;
            CustomBossChallenge.FailedUpdates.Clear();
        }

        // The parts after it still ran: the map effects are those of the first tier's boss
        AssertEquals(Patches.MixedBosses.Presented, 1, "The map effects are kept up after the failing part");
        yield return ToMainMenu();
    }
}

/// <summary>
/// The tier number on the boss panel doesn't throw when the panel's last star is missing (#112)
/// </summary>
public class TierStarsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 7};
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(CustomEditorDcm(), options));

        BossUI? ui = null;
        yield return WaitFor(() => (ui = UnityEngine.Object.FindObjectOfType<BossUI>()) != null, "The boss panel");
        var stars = ui!.stars;
        var kept = new UnityEngine.UI.Image[stars.Length];
        for (var i = 0; i < stars.Length; i++) kept[i] = stars[i];
        try
        {
            stars[stars.Length - 1] = null!;
            Visuals.TierStars.Show(ui);
            for (var i = 0; i < stars.Length; i++) stars[i] = null!;
            Visuals.TierStars.Show(ui);
        }
        finally
        {
            for (var i = 0; i < stars.Length; i++) stars[i] = kept[i];
        }

        yield return ToMainMenu();
    }
}

/// <summary>
/// A round whose snapshot can't be written doesn't stop the later rounds from being saved for Continue (#112)
/// </summary>
[FullSuiteOnly("plays rounds whose saves fail")]
public class FailedSnapshotTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 3, SpawnRounds = "40, 43, 46"};
        yield return StartCustomGame(options, Challenge(20).Build());
        NoAutoPlay();
        yield return PlayRound();
        AssertEquals(AssertNotNull(Store.TryLoad(), "The game after round 21")!.Latest.Snapshot.Round, 21, "Saved round");

        CustomBossRetries.FailNextSnapshot = true;
        yield return PlayRound();
        Assert(!CustomBossRetries.FailNextSnapshot, "The snapshot of round 22 was taken");
        Assert(CustomBossRetries.HasLastRound(22), "A round whose JSON failed can still be retried in this session");
        AssertEquals(AssertNotNull(Store.TryLoad(), "The game after round 22")!.Latest.Snapshot.Round, 21,
            "A round whose JSON failed isn't in the file");

        yield return PlayRound();
        AssertEquals(AssertNotNull(Store.TryLoad(), "The game after round 23")!.Latest.Snapshot.Round, 23,
            "The rounds after a failed snapshot are still saved");

        // A map save the game can't make must not stop its own end of the round, which this runs in
        var round = InGame.instance.bridge.GetCurrentRound() - 1;
        CustomBossRetries.FailNextMapSave = true;
        CustomBossRetries.OnRoundEnd(InGame.instance, round);
        Assert(!CustomBossRetries.FailNextMapSave, "The map save was tried");

        // A file that can't be written: one time is nothing to worry about, twice in a row the player is told
        using (new FileStream(Store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            CustomBossRetries.OnRoundEnd(InGame.instance, round);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert(GameObject.Find(Visuals.Announcer.TextName) == null, "Nothing is said about one failed write");
            CustomBossRetries.OnRoundEnd(InGame.instance, round);
            yield return new WaitForSecondsRealtime(1);
            var said = AssertNotNull(GameObject.Find(Visuals.Announcer.TextName), "The player is told the game isn't saved")!;
            var text = said.GetComponentInChildren<Il2CppTMPro.TMP_Text>();
            AssertEquals(text.Shown(), ScreenText.Plain(Texts.GameNotSaved.T()), "What the player is told");
        }
        yield return ToMainMenu();
    }
}

/// <summary>
/// When the game has no model for the later tiers, the match ends after the last tier it has, not after the ones it
/// lacks (#112). A game model can't be made to lack a tier, so this calls the same code on a running match.
/// </summary>
public class LimitTiersTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 5, SpawnRounds = "40, 50, 60, 70, 80"};
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(CustomEditorDcm(), options));

        var model = InGame.instance.GetGameModel();
        var dcm = InGameData.CurrentGame.dcModel;
        var modelEnd = model.endRound;
        var dcmEnd = dcm.startRules.endRound;
        Log($"End round of 5 tiers: game model {modelEnd}, challenge {dcmEnd}");

        var limited = CustomBossChallenge.LimitTiers(model, 3);
        AssertEquals(limited.Tiers, 3, "Tiers played");
        var shift = TierMath.EndRound(limited.EffectiveSpawnRounds) - TierMath.EndRound(options.EffectiveSpawnRounds);
        Assert(shift < 0, $"Three tiers end earlier than five: {shift}");
        AssertEquals(model.endRound, modelEnd + shift, "The match ends after the last tier it has");
        AssertEquals(dcm.startRules.endRound, dcmEnd + shift, "The challenge ends after the last tier it has");
        yield return ToMainMenu();
    }
}

/// <summary>
/// In Advanced Mode with Boss Event Rounds, each tier's own boss round is merged over the match's own round set, so
/// AlternateBloonsRounds is used for every tier, not only the first one's (#112)
/// </summary>
[FullSuiteOnly("games on alternate rounds")]
public class AlternateRoundsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var alternate = Il2CppAssets.Scripts.Data.GameData.Instance.RoundSetByName("AlternateRoundSet").rounds;
        var checkedRounds = 0;
        foreach (var boss in TierBossMath.Bosses)
        {
            if (boss == "Bloonarius") continue;
            var options = new BossOptions {Tiers = 2, TierBosses = $"Bloonarius,{boss}", BossEventRounds = true};
            var dcm = CustomEditorDcm();
            dcm.mode = "AlternateBloonsRounds";
            yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));

            var rounds = InGame.instance.GetGameModel().roundSet.rounds;
            foreach (var (round, tier, eventRound) in BossRoundsMath.TierEventRounds(options.EffectiveSpawnRounds, rounds.Length))
            {
                var set = BossOptions.BossEventRoundSet(options.BossOf(tier).Boss);
                if (set == options.BaseEventRoundSet || eventRound > alternate.Length) continue;
                var expected = BossEventRounds.RoundOf(set, eventRound, alternate[eventRound - 1]);
                if (expected == null) continue;
                AssertEquals(Groups(rounds[round - 1]), Groups(expected),
                    $"Round {round} of tier {tier} ({boss}) is its event round {eventRound} over the alternate rounds");
                checkedRounds++;
            }
            yield return ToMainMenu();
        }
        Assert(checkedRounds > 0, "No tier had a round of its own boss");
    }

    private static string Groups(Il2CppAssets.Scripts.Models.Rounds.RoundModel round) =>
        string.Join(";", round.groups.ToArray().Select(group => $"{group.bloon}x{group.count}@{group.start}-{group.end}"));
}

/// <summary>
/// In Advanced Mode, a Boss Speed or Boss Health that still applies on top of the tiers' own (from a code or an older
/// setup) shows its row, so the player can see and reset it (#112)
/// </summary>
public class AdvancedBossValuesTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        ClickBossCreator();
        yield return WaitForBossCreator();
        var editor = UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor.ChallengeEditor>();
        var section = AssertNotNull(Menus.BossEditorSection.Current, "No boss section")!;
        var options = new BossOptions {Tiers = 2, TierBosses = "Lych,Vortex"};

        var dcm = BossMode.DefaultDcm(options);
        BossMode.Replace(editor, options, dcm);
        section.Relayout();
        Assert(!section.BossSpeed.Row.activeSelf && !section.BossHealth.Row.activeSelf,
            "Boss Speed and Boss Health are hidden in Advanced Mode at 100 %");

        dcm = BossMode.DefaultDcm(options);
        dcm.bloonModifiers.bossSpeedMultiplier = 2;
        BossMode.Replace(editor, options, dcm);
        section.Relayout();
        Assert(section.BossSpeed.Row.activeSelf, "A Boss Speed of 200 % shows its row in Advanced Mode");
        Assert(!section.BossHealth.Row.activeSelf, "Boss Health at 100 % stays hidden");

        editor.dcm.bloonModifiers.bossSpeedMultiplier = 1;
        section.Relayout();
        Assert(!section.BossSpeed.Row.activeSelf, "Back at 100 %, Boss Speed is hidden again");
        yield return ToMainMenu();
    }
}

/// <summary>
/// Open question from #112: do the bloons Lych spawns count as bosses? They must not, or they would get a tier look
/// or count as a defeated tier.
/// </summary>
public class LychMinionsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Boss = Il2CppAssets.Scripts.Data.Boss.BossType.Lych, Tiers = 10};
        yield return TierLookScene.Start(options, data => LoadIntoGame(data));
        var model = InGame.instance.GetGameModel();
        var found = new System.Collections.Generic.List<string>();
        foreach (var elite in new[] {false, true})
        {
            for (var tier = 1; tier <= 10; tier++)
            {
                var boss = model.GetBloon(BossOptions.BossIdOf(options.Boss, elite, tier));
                if (boss == null) continue;
                foreach (var id in SpawnedBloonModifiers.SpawnedIds(boss))
                {
                    var spawned = model.GetBloon(id);
                    if (spawned == null) continue;
                    found.Add($"{id}{(spawned.isBoss ? " boss" : "")}{(spawned.isBossSegment ? " segment" : "")}");
                    Assert(!spawned.isBoss && !spawned.isBossSegment, $"{id}, spawned by {boss.id}, counts as a boss");
                }
            }
        }
        Log($"Bloons Lych spawns: {string.Join(", ", found.Distinct())}");
        Assert(found.Count > 0, "Lych spawns no bloons");
        yield return ToMainMenu();
    }
}

/// <summary>
/// Open question from #112: does the game reuse a destroyed bloon's object for a new one? If it does, the tier look
/// must still leave the old boss, and not stay on the new bloon.
/// </summary>
public class ReusedBloonTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Boss = Il2CppAssets.Scripts.Data.Boss.BossType.Bloonarius, Tiers = 10};
        yield return TierLookScene.Start(options, data => LoadIntoGame(data));

        Il2CppAssets.Scripts.Simulation.Bloons.Bloon? first = null;
        yield return TierLookScene.Spawn(options, 7, spawned => first = spawned);
        yield return new WaitForSecondsRealtime(Visuals.TierLookApplier.CheckInterval * 3);
        Assert(Visuals.TierLookApplier.Count > 0, "Tier 7 has the look");
        var pointer = first!.Pointer;

        // Right after removing it, a tier without a look; the game may hand it the old boss's object
        TierLookScene.RemoveBosses();
        Il2CppAssets.Scripts.Simulation.Bloons.Bloon? second = null;
        yield return TierLookScene.Spawn(options, 1, spawned => second = spawned);
        yield return new WaitForSecondsRealtime(Visuals.TierLookApplier.CheckInterval * 3);
        Log($"The tier 1 boss {(second!.Pointer == pointer ? "reuses" : "doesn't reuse")} the tier 7 boss's object");
        AssertEquals(Visuals.TierLookApplier.Count, 0, "Tier 1 has no look, even if it got the old boss's object");
        Assert(TierLookScene.Graphics().All(graphic => TierLookScene.Glows(graphic).Count == 0), "Tier 1 has no glow");
        yield return ToMainMenu();
    }
}
