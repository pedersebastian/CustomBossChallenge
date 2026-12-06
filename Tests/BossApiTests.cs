using System;
using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Base of the tests of the boss API (#363): they run against the test boss (#369), a mod of its own that adds one boss
/// from outside this DLL. Its DLL has to be in Mods and loaded with this one:
/// <c>--modhelper.only=CustomBossChallenge;CustomBossChallenge.TestBoss;</c> (Run-InGameTests.ps1 does both). The boss
/// says it is available only while <see cref="SwitchVariable"/> is 1, which the test sets itself and clears after.
/// </summary>
public abstract class BossApiTest : CustomBossTest
{
    protected const string TestBossName = "TestBoss";
    protected const string SwitchVariable = "CBC_TESTBOSS";

    /// <summary>The boss the test mod added, with a message that says what to do when it isn't there</summary>
    protected static BossType TestBoss
    {
        get
        {
            if (!BossList.TryParse(TestBossName, out var boss))
            {
                throw new InvalidOperationException("The test boss is not registered. Build TestBoss/CustomBossChallenge.TestBoss.csproj " +
                    "and start the game with --modhelper.only=CustomBossChallenge;CustomBossChallenge.TestBoss;");
            }

            return boss;
        }
    }

    protected sealed override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(SwitchVariable);
        System.Environment.SetEnvironmentVariable(SwitchVariable, "1");
        try
        {
            _ = TestBoss;
            yield return RunOn();
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(SwitchVariable, before);
        }
    }

    protected abstract IEnumerator RunOn();
}

/// <summary>
/// The test boss is found by name, plays as its host, is only offered while it says it is available, and gets models with
/// the health and speed of its tables
/// </summary>
public class BossApiRegistryTest : BossApiTest
{
    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        Assert(BossList.IsModBoss(boss), "A boss from another mod is a mod boss");
        Assert(!Enum.IsDefined(boss), "Its value is not one the game uses");
        AssertEquals(BossList.Name(boss), TestBossName, "Its name");
        AssertEquals(BossList.Host(boss), BossType.Bloonarius, "It plays as its host");
        var definition = BossApi.DefinitionOf(boss);
        AssertNotNull(definition, "The definition is kept");
        AssertEquals(definition!.Boss, boss, "The definition knows its value");

        Assert(BossList.IsAvailable(boss), "Available while the tests switch it on");
        Assert(BossList.Available.Contains(boss), "Listed for the Boss Creator");
        Assert(TierBossMath.Bosses.Contains(TestBossName), "Offered per tier");
        System.Environment.SetEnvironmentVariable(SwitchVariable, null);
        Assert(!BossList.IsAvailable(boss), "Not available without the switch");
        Assert(!BossList.Available.Contains(boss), "Not listed without the switch");
        Assert(BossList.IsKnown(boss), "Still known, so a setup with it is kept");
        System.Environment.SetEnvironmentVariable(SwitchVariable, "1");

        // Models: added once, from the host's, with the tables' numbers
        var game = Game.instance.model;
        BossApi.AddModels(game);
        AssertEquals(BossApi.AddModels(game), 0, "Adding again adds nothing");
        foreach (var elite in new[] {false, true})
        {
            for (var tier = 1; tier <= CbcApi.Tiers; tier++)
            {
                var id = BossOptions.BossIdOf(boss, elite, tier);
                AssertEquals(id, $"{TestBossName}{(elite ? "Elite" : "")}{tier}", "Model id");
                var model = game.GetBloon(id);
                AssertEquals(model.maxHealth, (elite ? definition.EliteTierHealth : definition.TierHealth)[tier - 1], $"{id} health");
                Assert(Approximately(model.speed, (elite ? definition.EliteTierSpeed : definition.TierSpeed)[tier - 1]), $"{id} speed {model.speed}");
                var host = game.GetBloon(BossOptions.BossIdOf(BossType.Bloonarius, elite, tier));
                Assert(model.maxHealth != host.maxHealth, $"{id} has its own health, not the host's");
                AssertEquals(model.behaviors.Length, host.behaviors.Length, $"{id} has the host's behaviours");
            }
        }

        AssertEquals(BossList.Name(BossType.Bloonarius), "Bloonarius", "The game's bosses are as they were");
        AssertEquals(BossApi.DefinitionOf(BossType.Bloonarius), null, "The game's bosses have no definition");
        yield break;
    }
}

/// <summary>
/// A setup with the test boss: read and written by name in codes, files and per-tier lists, kept while the boss is off,
/// and Random never gives a number
/// </summary>
public class BossApiSetupTest : BossApiTest
{
    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        var dcm = BaseDcm();
        var options = new BossOptions {Boss = boss, Elite = true, Tiers = 3, SpawnRounds = "40,41,42"}.Sanitized();
        AssertEquals(options.Boss, boss, "Sanitizing keeps the boss");
        Assert(options.UsesModBoss, "The setup uses a mod boss");

        var code = SetupCode.Encode(options, dcm);
        Assert(code.StartsWith("CBC8:"), $"A mod boss needs the version that can hold one: {code[..Math.Min(8, code.Length)]}");
        Assert(SetupCode.TryDecode(code, out var decoded, out _, out var problem), $"The code reads back: {problem}");
        AssertEquals(decoded.Boss, boss, "The boss of the code");
        AssertEquals(decoded, options, "The whole setup of the code");

        // Per tier, by name: neither a code nor the options hold the boss's number
        var mixed = new BossOptions {Tiers = 3, SpawnRounds = "40,41,42", TierBosses = $"Lych,{TestBossName}Elite,Random"}.Sanitized();
        AssertEquals(mixed.BossOf(2), (boss, true), "The second tier is the test boss");
        AssertEquals(mixed.BossId(2), $"{TestBossName}Elite2", "Its model");
        Assert(!mixed.TierBosses.Contains(((int) boss).ToString()), "No number in the list");
        Assert(SetupCode.TryDecode(SetupCode.Encode(mixed, dcm), out var mixedBack, out _, out problem), $"The mixed code reads back: {problem}");
        AssertEquals(mixedBack, mixed, "A boss per tier round-trips");
        var json = Newtonsoft.Json.JsonConvert.SerializeObject(mixed);
        Assert(!json.Contains(((int) boss).ToString()), $"No number in the file: {json}");

        // Random picks among what is available and leaves nothing Random, whichever boss it picks
        for (var seed = 0; seed < 30; seed++)
        {
            var resolved = mixed.ResolveRandom(new System.Random(seed));
            Assert(!resolved.HasRandom, "Random is resolved");
            AssertEquals(resolved.BossOf(2), (boss, true), "A chosen tier stays");
            Assert(BossList.IsKnown(resolved.BossOf(3).Item1), "Random picked a boss that exists");
        }

        // While the boss is off, a setup with it is still read and kept, but can't be played
        System.Environment.SetEnvironmentVariable(SwitchVariable, null);
        Assert(SetupCode.TryDecode(code, out var kept, out _, out problem), $"A code with an off boss is still read: {problem}");
        AssertEquals(kept.Boss, boss, "Kept while the boss is off");
        Assert(!BossList.Available.Contains(boss), "Not offered while off");
        yield break;
    }
}

/// <summary>
/// A custom game with the test boss: both tiers spawn as it, with the game's boss type and the host's boss data, and the
/// game is won
/// </summary>
public class BossApiGameTest : BossApiTest
{
    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        var options = new BossOptions {Boss = boss, Tiers = 2, SpawnRounds = "40,42"};
        var dcm = BaseDcm();
        dcm.startRules.round = 39;
        dcm.startRules.lives = dcm.startRules.maxLives = 5000;
        dcm.bloonModifiers.healthMultipliers.boss = 0.05f;
        dcm.disableMK = true;
        AssertEquals(Menus.BossEditorSection.PlayProblem(BaseDcm(), options), null, "The setup can be played");
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        Assert(ExtraTiers.HasAllTiers(InGame.instance.GetGameModel(), options), "The match has the boss's tiers");

        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        InGame.instance.bridge.SetFastForward(true);

        var highest = 0;
        var start = Time.realtimeSinceStartup;
        while (!InGame.instance.bridge.Simulation.gameWon)
        {
            if (InGame.instance.bridge.Simulation.GameOver) Fail($"Lost on round {InGame.instance.bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > 300) Fail($"No victory after 300s; highest tier {highest}");

            var current = manager.CurrentBoss;
            if (manager.CurrentBossTier > highest && current != null)
            {
                highest = manager.CurrentBossTier;
                AssertEquals(current.bloonModel.id, options.BossId(highest), "Spawned boss");
                AssertEquals(manager.sim.model.bossBloonType, TestBossName, $"Boss type of tier {highest}");
                AssertEquals(InGameData.CurrentGame.bossData.bossBloon, BossType.Bloonarius, $"Boss data of tier {highest} is the host's");
                AssertNotNull(UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.InGame.Races.BossUI>(), "The game's boss panel");
                Log($"tier {highest}: {current.bloonModel.id}, {current.health} health");
            }

            if (!InGame.instance.bridge.AreRoundsActive()) InGame.instance.bridge.StartRound();
            yield return null;
        }

        AssertEquals(highest, options.Tiers, "Won with the last tier");
        yield return ToMainMenu();
    }
}
