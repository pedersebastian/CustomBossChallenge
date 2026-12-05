using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.Rounds;
using Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Boss Event Rounds (#80): the boss events' own rounds, moved to the tiers' Spawn Rounds, and in Advanced Mode (#84)
/// every tier's round from its own boss; the game's own round sets stay as they are
/// </summary>
[FullSuiteOnly("plays games on the boss events' rounds (about 1 min)")]
public class BossEventRoundsGameTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        foreach (var boss in Enum.GetValues<BossType>())
        {
            AssertNotNull(GameData.Instance.MergeableRoundSetByName(BossOptions.BossEventRoundSet(boss)),
                $"The game's round set for {boss}");
        }

        var defaults = Rounds(GameData.Instance.RoundSetByName("DefaultRoundSet"));

        // Off, the default rounds, also in CHIMPS
        var chimps = BaseDcm();
        chimps.mode = BossOptions.ChimpsMode;
        yield return Play(new BossOptions(), chimps);
        AssertRounds(defaults, "Without Boss Event Rounds");
        var standard = BaseDcm();

        // Every boss's rounds as the game merges them, and the same from our own conversion for Advanced Mode
        var merged = new Dictionary<BossType, string[]>();
        var defaultRounds = GameData.Instance.RoundSetByName("DefaultRoundSet").rounds;
        foreach (var boss in Enum.GetValues<BossType>())
        {
            yield return Play(new BossOptions {Boss = boss, BossEventRounds = true}, standard);
            var game = InGame.instance.GetGameModel().roundSet.rounds;
            merged[boss] = Rounds(InGame.instance.GetGameModel().roundSet);
            var set = BossOptions.BossEventRoundSet(boss);
            foreach (var info in GameData.Instance.MergeableRoundSetByName(set).rounds)
            {
                var round = info.roundNumber;
                AssertEquals(Exact(BossEventRounds.RoundOf(set, round, defaultRounds[round - 1])!), Exact(game[round - 1]),
                    $"Round {round} of {set}, converted like the game merges it");
            }
        }

        // On, the boss's rounds where the event has them
        var events = merged[BossType.Bloonarius];
        Assert(events[39] != defaults[39], $"Round 40 is the default one: {events[39]}");
        AssertEquals(events[40], defaults[40], "Round 41 is no boss round");
        var on = new BossOptions {BossEventRounds = true};
        yield return Play(on, standard);
        Assert(!InGameData.CurrentGame.dcModel.roundSets.Contains("lych"), "Only the boss's own round set");

        // Moved with the tiers, also after a restart
        var moved = on with {SpawnRounds = "30, 50, 70, 90, 110"};
        var expected = Moved(events, moved);
        yield return Play(moved, standard);
        AssertRounds(expected, "Rounds moved to the spawn rounds");
        AssertEquals(Rounds(InGame.instance.GetGameModel().roundSet)[29], events[39], "Round 30 is the event's round 40");
        yield return Restart();
        AssertRounds(expected, "Rounds after a restart");

        // The game's Round Set choice (December 2026) is hidden in the Boss Creator and never played (#360): with one in
        // the setup a game plays the same rounds as without
        var alternate = GameRoundSetChoice("Alternate");
        var chosen = BaseDcm();
        ChallengePayloads.ChooseRoundSet(chosen, new Il2CppSystem.Nullable<RoundSetChoice>(alternate));
        Assert(!string.IsNullOrEmpty(chosen.roundSetRootId), $"The game keeps the Round Set choice elsewhere ({alternate.SetId})");
        yield return Play(on, chosen);
        AssertRounds(events, $"Boss Event Rounds with the Round Set {alternate.SetId} chosen");
        yield return Play(new BossOptions(), chosen);
        AssertRounds(defaults, $"Default rounds with the Round Set {alternate.SetId} chosen");

        // The other way round: a game that does get the choice plays other rounds, so the checks above would see it. The
        // game plays the set it put in the round sets, even without the choice's id.
        Assert(chosen.roundSets?.Contains(alternate.SetId) == true, $"The game no longer puts {alternate.SetId} in the round sets");
        if (InGame.instance != null) yield return ToMainMenu();
        var withChoice = BossGameLauncher.BuildInGameData(BaseDcm(), new BossOptions());
        (withChoice.dcModel.roundSets ??= new Il2CppSystem.Collections.Generic.List<string>()).Add(alternate.SetId);
        yield return LoadIntoGame(withChoice);
        var played = Rounds(InGame.instance.GetGameModel().roundSet);
        Assert(!played.SequenceEqual(defaults), $"The game ignores the Round Set {alternate.SetId} even when it gets it");

        // Advanced Mode: each tier arrives on its own boss's round, the other rounds follow the first tier's boss
        // (tier 2 gets a boss whose round 60 differs from Lych's, so the test sees where it comes from)
        var second = Enum.GetValues<BossType>().First(boss => merged[boss][59] != merged[BossType.Lych][59]);
        var advanced = on with {Tiers = 3, SpawnRounds = "30, 50, 70", TierBosses = $"Lych,{second}Elite,Bloonarius"};
        expected = Moved(merged[BossType.Lych], advanced);
        expected[49] = merged[second][59];
        expected[69] = merged[BossType.Bloonarius][79];
        yield return Play(advanced, standard);
        AssertRounds(expected, $"Advanced Mode, each tier with its own boss's round ({second} on tier 2)");

        // CHIMPS with the boss's own event rounds plays them exactly like Standard, also each tier's own in Advanced
        var own = on with {Boss = BossType.Dreadbloon, ChimpsRounds = ChimpsRounds.Own};
        yield return Play(own, chimps);
        AssertRounds(merged[BossType.Dreadbloon], "CHIMPS with the boss's own rounds plays Dreadbloon's");
        Assert(InGameData.CurrentGame.dcModel.roundSets.Contains("dreadbloon"), "The game merges the boss's own set in CHIMPS");
        Assert(!InGame.instance.GetGameModel().towerSellEnabled, "Still no selling in CHIMPS");
        yield return Play(advanced with {ChimpsRounds = ChimpsRounds.Own}, chimps);
        AssertRounds(expected, $"Advanced Mode in CHIMPS with the boss's own rounds ({second} on tier 2)");
        yield return Restart();
        AssertRounds(expected, "The same in CHIMPS after a restart");

        // Vortex first brings its extra rounds along
        yield return Play(on with {Tiers = 2, TierBosses = "Vortex,Lych"}, BaseDcm());
        var vortexFirst = Rounds(InGame.instance.GetGameModel().roundSet);
        AssertEquals(vortexFirst[4], merged[BossType.Vortex][4], "Round 5 follows Vortex on tier 1");
        Assert(vortexFirst[4].Contains("Yellow"), $"Vortex's round 5 has its Yellow bloons: {vortexFirst[4]}");
        AssertEquals(vortexFirst[59], merged[BossType.Lych][59], "Tier 2 arrives on Lych's round 60");

        // A Random tier plays the round of the boss it got, also after a restart
        var random = BossGameLauncher.Resolve(on with {Tiers = 2, TierBosses = "Lych,Random"});
        Assert(!random.HasRandom, "Random tiers get their boss when the game starts");
        yield return Play(random, standard);
        var picked = random.BossOf(2).Boss;
        AssertEquals(Rounds(InGame.instance.GetGameModel().roundSet)[59], merged[picked][59],
            $"The Random tier plays the round of {picked}");
        yield return Restart();
        AssertEquals(Rounds(InGame.instance.GetGameModel().roundSet)[59], merged[picked][59], "The same round after a restart");

        yield return ToMainMenu();
        AssertEquals(string.Join("|", Rounds(GameData.Instance.RoundSetByName("DefaultRoundSet"))), string.Join("|", defaults),
            "The game's own default rounds");
    }

    /// <summary>The rounds of a boss's event set, moved to the given options' spawn rounds</summary>
    private static string[] Moved(string[] rounds, BossOptions options) =>
        BossRoundsMath.Sources(options.EffectiveSpawnRounds, rounds.Length).Select(source => rounds[source - 1]).ToArray();

    /// <summary>A round's bloons with their exact times</summary>
    private static string Exact(RoundModel round) =>
        string.Join(" ", round.groups.Select(g => $"{g.count}x{g.bloon}@{g.start:R}-{g.end:R}"));

    private IEnumerator Play(BossOptions options, Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel dcm)
    {
        if (InGame.instance != null) yield return ToMainMenu();
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        Assert(CustomBossState.IsActive, "Custom state is not active in game");
    }

    /// <summary>The game's own Round Set choice whose set id holds <paramref name="name"/></summary>
    private static RoundSetChoice GameRoundSetChoice(string name)
    {
        var choices = new List<RoundSetChoice>();
        var enumerator = ChallengePayloads.RoundSetChoices(BaseDcm()).GetEnumerator();
        while (enumerator.Cast<Il2CppSystem.Collections.IEnumerator>().MoveNext()) choices.Add(enumerator.Current);
        return choices.FirstOrDefault(choice => choice.IsGameSet &&
                   choice.SetId?.Contains(name, StringComparison.OrdinalIgnoreCase) == true) ??
               throw new Exception("No game round set " + name + " in " + string.Join(", ", choices.Select(c => c.SetId)));
    }

    private IEnumerator Restart()
    {
        var simulation = InGame.instance.bridge.Simulation.Pointer;
        InGame.instance.RunRestart();
        yield return WaitFor(() => InGame.instance?.bridge?.Simulation != null &&
                                   InGame.instance.bridge.Simulation.Pointer != simulation, "Restarting the game", 30);
        yield return new WaitForSecondsRealtime(1);
    }

    private void AssertRounds(string[] expected, string what)
    {
        var actual = Rounds(InGame.instance.GetGameModel().roundSet);
        var differ = Enumerable.Range(0, Math.Max(actual.Length, expected.Length))
            .Where(i => i >= actual.Length || i >= expected.Length || actual[i] != expected[i]).Select(i => i + 1).ToList();
        if (differ.Count > 0) Fail($"{what}: rounds {string.Join(", ", differ.Take(10))} differ");
    }

    /// <summary>The bloons of every round, one text per round</summary>
    public static string[] Rounds(RoundSetModel set) => set.rounds.Select(round =>
        string.Join(" ", round.groups.Select(g => $"{g.count}x{g.bloon}@{g.start:0}-{g.end:0}"))).ToArray();
}

/// <summary>
/// Boss Event Rounds in CHIMPS play the CHIMPS boss events' own rounds, the same for every boss, which the game itself
/// doesn't have (#139). They move with the tiers like the boss sets, and games past round 140 go on into freeplay.
/// </summary>
[FullSuiteOnly("plays CHIMPS games on the boss events' rounds (about 1 min)")]
public class BossEventRoundsChimpsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        foreach (var set in new[] {BossOptions.ChimpsBossRoundSet, BossOptions.ChimpsBloonariusRoundSet})
        {
            AssertEquals(GameData.Instance.MergeableRoundSetByName(set) == null, true,
                $"The game has no {set} of its own (if it has now, check it against the mod's copy)");
        }
        var defaults = GameData.Instance.RoundSetByName("DefaultRoundSet").rounds;
        string[] Expected(string set) => Enumerable.Range(0, defaults.Length).Select(i => i < ChimpsRoundSet.Rounds(set).Count
            ? Exact(ChimpsRoundSet.Rounds(set)[i].Groups)
            : Exact(defaults[i])).ToArray();
        var expected = Expected(BossOptions.ChimpsBossRoundSet);
        var earlier = Expected(BossOptions.ChimpsBloonariusRoundSet);
        Assert(expected[0] != earlier[0], "The two CHIMPS sets have different first rounds");
        var chimps = BaseDcm();
        chimps.mode = BossOptions.ChimpsMode;

        // Prepare turns selling off in CHIMPS only, and Unprepare gives the setup the editor's own value back
        var prepared = ConfigApplier.Prepare(chimps, new BossOptions());
        Assert(prepared.disableSelling && !chimps.disableSelling, "Prepare turns selling off in CHIMPS, on a copy");
        Assert(!ConfigApplier.Unprepare(prepared).disableSelling, "The CHIMPS setup gets Disable Selling back off");
        var standardNoSelling = BaseDcm();
        standardNoSelling.disableSelling = true;
        Assert(ConfigApplier.Unprepare(ConfigApplier.Prepare(standardNoSelling, new BossOptions())).disableSelling,
            "The player's own Disable Selling stays in other modes");
        Assert(!ConfigApplier.Prepare(BaseDcm(), new BossOptions()).disableSelling, "Selling stays in Standard");

        // CHIMPS has no selling, like the game's own CHIMPS, also without Boss Event Rounds; other modes keep it
        yield return Play(new BossOptions(), chimps);
        Assert(!InGame.instance.GetGameModel().towerSellEnabled, "No selling in CHIMPS");
        yield return Play(new BossOptions(), BaseDcm());
        Assert(InGame.instance.GetGameModel().towerSellEnabled, "Selling in Standard");
        var noSelling = BaseDcm();
        noSelling.disableSelling = true;
        yield return Play(new BossOptions(), noSelling);
        Assert(!InGame.instance.GetGameModel().towerSellEnabled, "The challenge's own Disable Selling still works");

        // Every boss gets the same rounds, as the mod's copy has them, and the challenge has no round set to merge:
        // the newest CHIMPS event's by default, the earlier ones' when picked
        var on = new BossOptions {BossEventRounds = true};
        foreach (var boss in new[] {BossType.Lych, BossType.Dreadbloon})
        {
            yield return Play(on with {Boss = boss}, chimps);
            AssertRounds(expected, $"Newest CHIMPS rounds with {boss}");
            AssertEquals(InGameData.CurrentGame.dcModel.roundSets?.Count ?? 0, 0, "No round set for the game to merge");
        }
        foreach (var boss in new[] {BossType.Diamondback, BossType.Bloonarius})
        {
            yield return Play(on with {Boss = boss, ChimpsRounds = ChimpsRounds.Earlier}, chimps);
            AssertRounds(earlier, $"Earlier CHIMPS rounds with {boss}");
            AssertEquals(InGameData.CurrentGame.dcModel.roundSets?.Count ?? 0, 0, "No round set for the game to merge");
        }

        // The pick is only for CHIMPS: Standard plays the boss's own rounds with either
        yield return Play(on with {Boss = BossType.Lych, ChimpsRounds = ChimpsRounds.Earlier}, BaseDcm());
        Assert(Exact(InGame.instance.GetGameModel().roundSet.rounds[0]) != earlier[0], "Standard ignores the CHIMPS pick");

        // Moved with the tiers, also after a restart
        var moved = on with {SpawnRounds = "30, 50, 70, 90, 110"};
        var movedRounds = BossRoundsMath.Sources(moved.EffectiveSpawnRounds, expected.Length)
            .Select(source => expected[source - 1]).ToArray();
        yield return Play(moved, chimps);
        AssertRounds(movedRounds, "CHIMPS rounds moved to the spawn rounds");
        AssertEquals(Exact(InGame.instance.GetGameModel().roundSet.rounds[29]), expected[39], "Round 30 is the event's round 40");
        yield return Restart();
        AssertRounds(movedRounds, "CHIMPS rounds after a restart");

        // Advanced Mode: every tier plays the same set, so nothing comes from the tiers' own bosses
        yield return Play(on with {Tiers = 3, TierBosses = "Lych,Vortex,Bloonarius"}, chimps);
        AssertRounds(expected, "Advanced Mode in CHIMPS");

        // Standard still plays the boss's own rounds
        yield return Play(on with {Boss = BossType.Lych}, BaseDcm());
        Assert(Exact(InGame.instance.GetGameModel().roundSet.rounds[0]) != expected[0], "Standard keeps the boss's own round 1");

        // Past round 140: the set keeps the game's length and freeplay takes over, and a tier there still comes
        var late = on with {Tiers = 7, SpawnRounds = "40, 60, 80, 100, 120, 145, 160"};
        yield return Play(late, chimps);
        AssertEquals(InGame.instance.GetGameModel().roundSet.rounds.Length, defaults.Length, "The round set keeps its length");
        AssertRounds(expected, "Rounds 1-140 with tiers past 140");
        yield return PlayFrom(145, late);

        yield return ToMainMenu();
        AssertEquals(string.Join("|", defaults.Select(Exact)), string.Join("|", GameData.Instance.RoundSetByName("DefaultRoundSet").rounds.Select(Exact)),
            "The game's own default rounds");
    }

    /// <summary>Jumps to <paramref name="round"/> (counted from 1) and plays it: bloons come, and so does the tier due there</summary>
    private IEnumerator PlayFrom(int round, BossOptions options)
    {
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        spawner.SetRound(round - 1);
        bridge.SetFastForward(true);
        bridge.StartRound();
        var tier = Array.IndexOf(options.EffectiveSpawnRounds, round) + 1;
        var start = Time.realtimeSinceStartup;
        var bloons = 0;
        while (Time.realtimeSinceStartup - start < 60)
        {
            bloons = Math.Max(bloons, InGame.instance.GetBloons().Count);
            var boss = spawner.bossBloonManager.CurrentBoss;
            if (bloons > 1 && (tier == 0 || boss != null && boss.bloonModel.id == options.BossId(tier))) break;
            yield return new WaitForSecondsRealtime(0.25f);
        }
        Log($"round {bridge.GetCurrentRound() + 1}: {bloons} bloons, boss {spawner.bossBloonManager.CurrentBoss?.bloonModel.id}");
        AssertEquals(bridge.GetCurrentRound() + 1, round, "The round played");
        Assert(bloons > 1, $"Round {round} has freeplay bloons");
        if (tier > 0) AssertEquals(spawner.bossBloonManager.CurrentBoss?.bloonModel.id, options.BossId(tier), $"Tier {tier} on round {round}");
        bridge.SetFastForward(false);
    }

    private static string Exact(RoundModel round) =>
        string.Join(" ", round.groups.Select(g => $"{g.count}x{g.bloon}@{g.start:R}-{g.end:R}"));

    /// <summary>The mod's copy of a round, in frames like the game's rounds</summary>
    private static string Exact(IEnumerable<ChimpsRoundSet.Group> groups) =>
        string.Join(" ", groups.Select(g => $"{g.Count}x{g.Bloon}@{g.Start * 60f:R}-{g.End * 60f:R}"));

    private IEnumerator Play(BossOptions options, Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel dcm)
    {
        if (InGame.instance != null) yield return ToMainMenu();
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        Assert(CustomBossState.IsActive, "Custom state is not active in game");
    }

    private IEnumerator Restart()
    {
        var simulation = InGame.instance.bridge.Simulation.Pointer;
        InGame.instance.RunRestart();
        yield return WaitFor(() => InGame.instance?.bridge?.Simulation != null &&
                                   InGame.instance.bridge.Simulation.Pointer != simulation, "Restarting the game", 30);
        yield return new WaitForSecondsRealtime(1);
    }

    private void AssertRounds(string[] expected, string what)
    {
        var actual = InGame.instance.GetGameModel().roundSet.rounds.Select(Exact).ToArray();
        var differ = Enumerable.Range(0, Math.Max(actual.Length, expected.Length))
            .Where(i => i >= actual.Length || i >= expected.Length || actual[i] != expected[i]).Select(i => i + 1).ToList();
        if (differ.Count > 0)
        {
            var first = differ[0] - 1;
            Fail($"{what}: rounds {string.Join(", ", differ.Take(10))} differ, e.g. " +
                 $"{(first < actual.Length ? actual[first] : "none")} instead of {(first < expected.Length ? expected[first] : "none")}");
        }
    }
}

/// <summary>
/// A game with Boss Event Rounds is continued with them, from a file older versions of the mod leave alone, and saving
/// the setup again doesn't keep the round set in the challenge
/// </summary>
[FullSuiteOnly("continues games on the boss events' rounds (about 1 min)")]
public class BossEventRoundsContinueTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 3, SpawnRounds = "30, 32, 34", BossEventRounds = true};
        yield return StartCustomGame(options, Challenge(28).Build());
        var rounds = BossEventRoundsGameTest.Rounds(InGame.instance.GetGameModel().roundSet);
        yield return PlayRound();
        Assert(System.IO.File.ReadAllText(Store.FilePath).Contains($"\"Version\": {ContinueStore.Version}"),
            "A game with Boss Event Rounds is saved as version 3");

        var game = AssertNotNull(Store.TryLoad(), "Round 29 was not saved")!;
        AssertEquals(game.Options, options, "Options in the file");
        Assert(!ConfigApplier.Unprepare(game.Dcm).roundSets.Contains("bloonarius"),
            "The round set is no part of the setup");

        yield return CloseGame();
        BossGameLauncher.Continue(game);
        yield return WaitForLoadedGame();
        AssertCustomGame(options);
        AssertEquals(string.Join("|", BossEventRoundsGameTest.Rounds(InGame.instance.GetGameModel().roundSet)),
            string.Join("|", rounds), "Rounds of the continued game");

        // Advanced Mode, with every tier's own round
        var mixed = options with {TierBosses = "Vortex,Lych,Phayze"};
        yield return CloseGame();
        yield return StartCustomGame(mixed, Challenge(28).Build());
        rounds = BossEventRoundsGameTest.Rounds(InGame.instance.GetGameModel().roundSet);
        yield return PlayRound();
        game = AssertNotNull(Store.TryLoad(), "Round 29 of the Advanced game was not saved")!;
        AssertEquals(game.Options, mixed, "Advanced options in the file");
        yield return CloseGame();
        BossGameLauncher.Continue(game);
        yield return WaitForLoadedGame();
        AssertCustomGame(mixed);
        AssertEquals(string.Join("|", BossEventRoundsGameTest.Rounds(InGame.instance.GetGameModel().roundSet)),
            string.Join("|", rounds), "Rounds of the continued Advanced game");
        yield return ToMainMenu();
    }
}

/// <summary>
/// The Boss Event Rounds tick in the Boss Creator: right under Spawn Rounds, in Standard and Advanced Mode, with Undo,
/// the keyboard, the reset and a version 4 code
/// </summary>
public class BossEventRoundsCreatorTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        yield return Edit();
        yield return ToMainMenu();
    }

    private IEnumerator Edit()
    {
        BossMode.Enter();
        yield return WaitFor(() => Menus.BossEditorSection.Current?.Editor != null &&
                                   Il2CppAssets.Scripts.Unity.Menu.MenuManager.instance.GetCurrentMenu()?.GetIl2CppType().Name ==
                                   nameof(Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor.ChallengeEditor),
            "Opening the Boss Creator");
        yield return new WaitForSecondsRealtime(1);
        var section = Menus.BossEditorSection.Current!;
        section.ResetAll();
        var row = section.BossEventRoundsRow;

        // A new setup plays the boss events' rounds (#251)
        Assert(BossMode.Options.BossEventRounds && section.BossEventRounds.Toggle.isOn, "Boss Event Rounds start on");
        Assert(row.activeInHierarchy, "The tick shows in Standard");
        var spawnRounds = section.SpawnRounds.transform.parent;
        AssertEquals(row.transform.GetSiblingIndex(), spawnRounds.GetSiblingIndex() + 1, "The tick is right under Spawn Rounds");

        // The tick, and Undo
        section.BossEventRounds.Toggle.isOn = false;
        Assert(!BossMode.Options.BossEventRounds, "Unticking turns Boss Event Rounds off");
        BossHistory.Undo(section.Editor);
        yield return null;
        Assert(BossMode.Options.BossEventRounds && section.BossEventRounds.Toggle.isOn, "Undo turns it on again");
        BossHistory.Redo(section.Editor);
        yield return null;
        Assert(!BossMode.Options.BossEventRounds && !section.BossEventRounds.Toggle.isOn, "Redo turns it off again");
        section.BossEventRounds.Toggle.isOn = true;
        Assert(BossMode.Options.BossEventRounds && section.BossEventRounds.Toggle.isOn, "Ticking turns it on");

        // Apopalypse plays its own random rounds: the row goes away and the option keeps its value for later (#354)
        {
            var apopalypseEditor = section.Editor;
            var before = apopalypseEditor.gameModeDropdown.value;
            var apopalypse = apopalypseEditor.gameModes.IndexOf(BossOptions.ApopalypseMode);
            Assert(apopalypse >= 0, "The editor offers Apopalypse");
            apopalypseEditor.gameModeDropdown.value = apopalypse;
            apopalypseEditor.ApplyUiSettingsToDCM();
            yield return null;
            Assert(!row.activeSelf, "No Boss Event Rounds in Apopalypse");
            Assert(BossMode.Options.BossEventRounds, "The option stays on in Apopalypse");
            Assert(!BossMode.Options.UsesBossEventRoundsIn(apopalypseEditor.dcm.mode), "Apopalypse doesn't play them");
            apopalypseEditor.gameModeDropdown.value = before;
            apopalypseEditor.ApplyUiSettingsToDCM();
            yield return null;
            Assert(row.activeSelf && section.BossEventRounds.Toggle.isOn, "The tick is back, still on, out of Apopalypse");
        }

        // In CHIMPS the Tier Preview warns that the CHIMPS events' rounds are much harder (#139), and only then
        bool Warned() => section.Strip.Warnings.Any(w => w.Kind == SetupWarning.ChimpsEventRounds);
        Assert(!Warned(), "No CHIMPS warning in Standard");
        // Through the editor's own mode dropdown, like the player
        var editor = section.Editor;
        var mode = editor.gameModeDropdown.value;
        var chimpsIndex = editor.gameModes.IndexOf(BossOptions.ChimpsMode);
        Assert(chimpsIndex >= 0, "The editor offers CHIMPS");
        editor.gameModeDropdown.value = chimpsIndex;
        editor.ApplyUiSettingsToDCM();
        yield return null;
        AssertEquals(editor.dcm.mode, BossOptions.ChimpsMode, "CHIMPS picked");
        Assert(Warned(), "CHIMPS with Boss Event Rounds warns about the CHIMPS events' rounds");

        // In CHIMPS the tick makes room for a dropdown: Off, the newest CHIMPS event's rounds, the earlier ones' or the
        // boss's own
        var chimpsRounds = section.ChimpsEventRounds;
        Assert(chimpsRounds.gameObject.activeInHierarchy && !section.BossEventRounds.gameObject.activeSelf,
            "CHIMPS shows the dropdown in place of the tick");
        Assert(section.ChimpsRoundsInfo.gameObject.activeInHierarchy, "The dropdown's i explains the round sets (#157)");
        section.ChimpsRoundsInfo.Button.onClick.Invoke();
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup? infoPopup = null;
        yield return WaitFor(() => (infoPopup = Il2CppAssets.Scripts.Unity.UI_New.Popups.PopupScreen.instance.GetFirstActivePopup()) != null,
            "Opening the CHIMPS info popup");
        Assert(infoPopup!.body.Shows(Menus.Texts.ChimpsRoundsInfo.T()), $"CHIMPS info popup text: {infoPopup.body.Shown()}");
        // Counted in the text as written: shaping Arabic changes its line breaks
        AssertEquals(Menus.LanguageText.WrittenText(Menus.Texts.ChimpsRoundsInfo).Split("\n\n").Length, 5, "Both CHIMPS sets, the boss rounds and the boss's own rounds");
        infoPopup.TryHidePop();
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(chimpsRounds.Dropdown.options.Count, 4, "Off, newest, earlier and the boss's own");
        Assert(chimpsRounds.TemplatePanel.RectTransform.sizeDelta.y >= 4 * Menus.BossEditorSection.ChimpsItemHeight,
            $"The opened list has room for all four entries: {chimpsRounds.TemplatePanel.RectTransform.sizeDelta.y}");
        Assert(chimpsRounds.TemplatePanel.transform.Find(Menus.EditorRows.ListFrameName) != null, "The opened list has its frame");
        AssertEquals(chimpsRounds.Dropdown.captionText.Shown(), ScreenText.Plain(Menus.Texts.ChimpsRoundsNewest.T()),
            $"The entry's text as it is, not taken for a key (option '{chimpsRounds.Dropdown.options[1].text}')");
        AssertEquals(chimpsRounds.Dropdown.value, 1, "Ticked shows the newest CHIMPS rounds");
        // The mode change becomes its own Undo step once the editor's rules are looked at again
        yield return new WaitForSecondsRealtime(BossHistory.RulesCheckInterval + 0.2f);
        chimpsRounds.Dropdown.value = 2;
        yield return null;
        Assert(BossMode.Options is {BossEventRounds: true, ChimpsRounds: ChimpsRounds.Earlier}, "Picking the earlier rounds");
        Assert(Warned(), "The earlier CHIMPS rounds warn too");
        var earlierCode = SetupCode.Encode(BossMode.Options, editor.dcm);
        Assert(SetupCode.TryDecode(earlierCode, out var earlierRead, out _, out var earlierProblem), $"The code reads back: {earlierProblem}");
        AssertEquals(earlierRead, BossMode.Options, "The earlier CHIMPS rounds read back from the code");
        Assert(Menus.BossEditorSection.Summary(earlierRead, editor.dcm).Contains(Menus.Texts.ChimpsRoundsEarlier.T()),
            "The summary says which CHIMPS rounds");
        BossHistory.Undo(editor);
        yield return null;
        Assert(BossMode.Options.ChimpsRounds == ChimpsRounds.Newest && chimpsRounds.Dropdown.value == 1, "Undo goes back to the newest");
        BossHistory.Redo(editor);
        yield return null;
        Assert(BossMode.Options.ChimpsRounds == ChimpsRounds.Earlier && chimpsRounds.Dropdown.value == 2, "Redo picks the earlier again");
        chimpsRounds.Dropdown.value = 3;
        yield return null;
        Assert(BossMode.Options is {BossEventRounds: true, ChimpsRounds: ChimpsRounds.Own}, "Picking the boss's own rounds");
        Assert(!Warned(), "The boss's own rounds don't warn about the CHIMPS events' rounds");
        AssertEquals(BossMode.Options.BaseEventRoundSetIn(BossOptions.ChimpsMode), BossOptions.BossEventRoundSet(BossMode.Options.Boss),
            "The boss's own rounds play the boss's own set");
        var ownCode = SetupCode.Encode(BossMode.Options, editor.dcm);
        Assert(ownCode.StartsWith(SetupCode.Version5Prefix), $"The boss's own rounds in CHIMPS give a version 5 code: {ownCode}");
        Assert(SetupCode.TryDecode(ownCode, out var ownRead, out _, out var ownProblem), $"The code reads back: {ownProblem}");
        AssertEquals(ownRead, BossMode.Options, "The boss's own rounds read back from the code");
        Assert(Menus.BossEditorSection.Summary(ownRead, editor.dcm).Contains(Menus.Texts.ChimpsRoundsOwn.T()),
            "The summary names the boss's own rounds");
        chimpsRounds.Dropdown.value = 0;
        yield return null;
        Assert(!BossMode.Options.BossEventRounds, "Off turns Boss Event Rounds off");
        Assert(!Warned(), "No CHIMPS warning without Boss Event Rounds");
        chimpsRounds.Dropdown.value = 1;
        yield return null;
        Assert(BossMode.Options is {BossEventRounds: true, ChimpsRounds: ChimpsRounds.Newest}, "Back on the newest");
        // Too long for one line at a readable size, so it wraps onto two and the row makes room for both (#139)
        // In English; another language may say it in one line (#291), so there the row must fit the text it has
        var index = section.Strip.Warnings.FindIndex(w => w.Kind == SetupWarning.ChimpsEventRounds);
        var rows = section.Strip.NoteRows[index];
        if (Il2CppNinjaKiwi.Localization.LocalizationManager.Instance.ActiveLanguage.ToString() == "English")
            AssertEquals(rows, TierStrip.MaxNoteRows, "The CHIMPS warning takes two lines");
        var note = section.Strip.Notes[index].Text;
        note.ForceMeshUpdate();
        Assert(note.textInfo.lineCount <= rows && note.fontSize >= TierStrip.NoteMinFontSize - 0.5f,
            $"The CHIMPS warning must fit its {rows} line(s) at a readable size: {note.textInfo.lineCount} line(s) at {note.fontSize}");
        AssertEquals(section.Strip.Row.GetComponent<RectTransform>().sizeDelta.y, TierStrip.HeightFor(section.Strip.TextRows),
            "The row has room for both lines");
        var folder = System.Environment.GetEnvironmentVariable(ScreenshotTour.EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            var scroll = section.Editor.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            var position = scroll.verticalNormalizedPosition;
            scroll.verticalNormalizedPosition = 0.8f;
            yield return new WaitForSecondsRealtime(1);
            yield return ScreenshotTour.Capture(folder, "chimps-warning");
            foreach (var at in new[] {0.6f, 0.45f, 0.3f})
            {
                scroll.verticalNormalizedPosition = at;
                yield return new WaitForSecondsRealtime(1);
                yield return ScreenshotTour.Capture(folder, $"chimps-dropdown-{(int) (at * 100)}");
            }
            // The opened list, with every entry in full
            scroll.verticalNormalizedPosition = 0.45f;
            chimpsRounds.Dropdown.Show();
            yield return new WaitForSecondsRealtime(1);
            yield return ScreenshotTour.Capture(folder, "chimps-dropdown-open");
            chimpsRounds.Dropdown.Hide();
            yield return new WaitForSecondsRealtime(0.5f);
            scroll.verticalNormalizedPosition = position;
        }
        Assert(Menus.BossEditorSection.PlayProblem(section.Editor.dcm, BossMode.Options) == null, "The warning doesn't stop Play");
        editor.gameModeDropdown.value = mode;
        editor.ApplyUiSettingsToDCM();
        yield return null;
        Assert(!Warned(), "No CHIMPS warning after going back to Standard");
        Assert(section.BossEventRounds.gameObject.activeSelf && !chimpsRounds.gameObject.activeSelf, "Standard shows the tick again");
        Assert(section.BossEventRounds.Toggle.isOn, "The tick shows Boss Event Rounds on");

        // Codes and the setup summary
        var code = SetupCode.Encode(BossMode.Options, section.Editor.dcm);
        Assert(code.StartsWith(SetupCode.Version4Prefix), $"Boss Event Rounds give a version 4 code: {code}");
        Assert(SetupCode.TryDecode(code, out var read, out _, out var problem), $"The code reads back: {problem}");
        AssertEquals(read, BossMode.Options, "Options read back from the code");
        Assert(Menus.BossEditorSection.Summary(read, section.Editor.dcm).Contains(Menus.Texts.BossEventRounds.T()),
            "The pasted code's summary mentions Boss Event Rounds");

        // Advanced Mode shows the tick too, still right under Spawn Rounds, and plays it (#84)
        section.SetAdvanced(true);
        yield return null;
        Assert(row.activeInHierarchy && section.BossEventRounds.Toggle.isOn, "Advanced shows the tick, still on");
        AssertEquals(row.transform.GetSiblingIndex(), spawnRounds.GetSiblingIndex() + 1, "Under Spawn Rounds in Advanced");
        Assert(BossMode.Options.Mixed && BossMode.Options.UsesBossEventRounds, "Advanced plays the event rounds");
        var mixedCode = SetupCode.Encode(BossMode.Options, section.Editor.dcm);
        Assert(mixedCode.StartsWith(SetupCode.Version4Prefix), $"Advanced with the tick is a version 4 code: {mixedCode}");
        Assert(SetupCode.TryDecode(mixedCode, out var mixedRead, out _, out problem), $"The Advanced code reads back: {problem}");
        AssertEquals(mixedRead, BossMode.Options, "Advanced options read back from the code");
        section.SetAdvanced(false);
        yield return null;
        Assert(row.activeInHierarchy && section.BossEventRounds.Toggle.isOn, "Standard shows the tick again, still on");

        // The keyboard: Enter toggles, Delete puts back a new setup's, on (#251)
        var stop = section.FocusStops.Single(s => s.Name == "BossEventRounds");
        stop.Activate!();
        Assert(!BossMode.Options.BossEventRounds, "Enter on the tick turns it off");
        stop.Activate!();
        Assert(BossMode.Options.BossEventRounds, "Enter again turns it on");
        stop.Activate!();
        stop.Reset!();
        Assert(BossMode.Options.BossEventRounds && section.BossEventRounds.Toggle.isOn, "Delete turns it on again");

        // The reset turns it on too
        section.BossEventRounds.Toggle.isOn = false;
        section.ResetAll();
        Assert(BossMode.Options.BossEventRounds && section.BossEventRounds.Toggle.isOn, "Reset turns it on");
    }
}
