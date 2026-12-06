using System;
using System.Collections;
using System.Collections.Generic;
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

/// <summary>
/// A boss for the tests of <see cref="BossApi"/>: it implements the interface and not <see cref="ModCustomBoss"/>, so Mod
/// Helper doesn't find it and the real list never gets it. What it says, and whether it throws, is set by each test.
/// </summary>
internal sealed class StubBoss : IBossDefinition
{
    public string BossName { get; set; } = "Stub";
    public BossType Host { get; set; } = BossType.Bloonarius;
    public int ApiVersion { get; set; } = CbcApi.Version;
    public string MinCbcVersion { get; set; } = "";
    public IReadOnlyList<int> TierHealth { get; set; } = [10, 20, 30, 40, 50];
    public IReadOnlyList<int> EliteTierHealth { get; set; } = [10, 20, 30, 40, 50];
    public IReadOnlyList<float> TierSpeed { get; set; } = [1f, 1f, 1f, 1f, 1f];
    public IReadOnlyList<float> EliteTierSpeed { get; set; } = [1f, 1f, 1f, 1f, 1f];
    public bool IsAvailable { get; set; } = true;
    public double DifficultyWeight { get; set; } = 0.9;
    public double SkullWeight { get; set; } = 0.25;
    public int OwnSkulls { get; set; } = 3;
    public int EliteOwnSkulls { get; set; } = 6;
    public string SourceName { get; set; } = "Stub Mod";

    public BossType? Registered { get; private set; }
    public int ModelsToAdd { get; set; }
    public bool ThrowOnModels { get; set; }
    public Action<StubBoss>? OnModels { get; set; }

    public void SetRegistered(BossType boss) => Registered = boss;

    public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel)
    {
        OnModels?.Invoke(this);
        if (ThrowOnModels) throw new InvalidOperationException("This boss can't make its models");
        return ModelsToAdd;
    }
}

/// <summary>
/// What <see cref="BossApi"/> does with bosses that are good, broken or clash: a good one is added with everything it said,
/// a broken one is refused with a message and never throws, and none of them stops the next. Each test has a list of its
/// own, so none of it reaches the real one.
/// </summary>
public class BossApiRegistrationTest : CustomBossTest
{
    private const string CbcVersion = "2.17.0";

    protected override IEnumerator Run()
    {
        // A good boss is added with its name, host, rating and availability, and is told its value
        var registry = new BossRegistry();
        var api = new BossApi(registry);
        var good = new StubBoss {BossName = "Alpha", Host = BossType.Vortex, SourceName = "Alpha Mod"};
        Assert(api.Register(good, CbcVersion), "A good boss is added");
        var info = registry.Info("Alpha");
        AssertNotNull(info, "It is on the list");
        AssertEquals(good.Registered, info!.Id, "It was told its value");
        AssertEquals(info.Host, BossType.Vortex, "Its host");
        AssertEquals(info.Source, "Alpha Mod", "Its mod");
        AssertEquals(info.Rating, new BossRating(0.9, 0.25, 3, 6), "Its rating");
        AssertEquals(api.Find(info.Id), good, "Its definition is kept");
        Assert(registry.IsAvailable(info.Id), "Available when it says so");
        good.IsAvailable = false;
        Assert(!registry.IsAvailable(info.Id), "Not available when it says no");

        // The same boss again is the same boss, not a second one with a taken name
        var count = registry.Ids.Length;
        Assert(api.Register(good, CbcVersion), "The same boss twice is still added");
        AssertEquals(registry.Ids.Length, count, "No second boss from the same instance");

        // Broken bosses are refused, and none of them throws or stops the next
        var broken = new (string What, StubBoss Boss)[]
        {
            ("a newer API than this CBC has", new StubBoss {BossName = "Newer", ApiVersion = CbcApi.Version + 1}),
            ("API version 0", new StubBoss {BossName = "Zero", ApiVersion = 0}),
            ("a CBC newer than this", new StubBoss {BossName = "Needy", MinCbcVersion = "99.0.0"}),
            ("a lowest CBC that is no version", new StubBoss {BossName = "Odd", MinCbcVersion = "later"}),
            ("a health table of 4", new StubBoss {BossName = "Short", TierHealth = [1, 2, 3, 4]}),
            ("health 0", new StubBoss {BossName = "Zeroed", EliteTierHealth = [1, 2, 0, 4, 5]}),
            ("no speed", new StubBoss {BossName = "Still", TierSpeed = [1, 1, 1, 0, 1]}),
            ("a null table", new StubBoss {BossName = "Empty", TierHealth = null!}),
            ("a name that ends with a digit", new StubBoss {BossName = "Spike2"}),
            ("an empty name", new StubBoss {BossName = ""}),
            ("a game boss's name", new StubBoss {BossName = "lych"}),
            ("a taken name", new StubBoss {BossName = "ALPHA"}),
            ("a host the game doesn't have", new StubBoss {BossName = "Hosted", Host = (BossType) 77}),
        };
        foreach (var (what, boss) in broken)
        {
            Assert(!api.Register(boss, CbcVersion), $"A boss with {what} is refused");
            AssertEquals(boss.Registered, null, $"A boss with {what} is not told a value");
        }

        AssertEquals(registry.Ids.Length, count, "Nothing broken got on the list");

        // A boss whose own code throws is refused too, wherever it throws
        var throwing = new ThrowingBoss();
        Assert(!api.Register(throwing, CbcVersion), "A boss that throws when asked its name is refused");
        var late = new StubBoss {BossName = "Omega"};
        Assert(api.Register(late, CbcVersion), "A good boss after the broken ones is still added");
        Assert(registry.Info("Omega") != null, "Omega is on the list");

        // Availability that throws is "no", not a crash
        var shaky = new StubBoss {BossName = "Shaky"};
        api.Register(new ShakyAvailability(shaky), CbcVersion);
        var shakyInfo = registry.Info("Shaky");
        AssertNotNull(shakyInfo, "Shaky is on the list");
        Assert(!registry.IsAvailable(shakyInfo!.Id), "A check that throws means not available");
        yield break;
    }

    /// <summary>A boss that throws the moment it is asked anything</summary>
    private sealed class ThrowingBoss : IBossDefinition
    {
        private static T Throw<T>() => throw new InvalidOperationException("This boss throws");
        public string BossName => Throw<string>();
        public BossType Host => Throw<BossType>();
        public int ApiVersion => Throw<int>();
        public string MinCbcVersion => Throw<string>();
        public IReadOnlyList<int> TierHealth => Throw<IReadOnlyList<int>>();
        public IReadOnlyList<int> EliteTierHealth => Throw<IReadOnlyList<int>>();
        public IReadOnlyList<float> TierSpeed => Throw<IReadOnlyList<float>>();
        public IReadOnlyList<float> EliteTierSpeed => Throw<IReadOnlyList<float>>();
        public bool IsAvailable => Throw<bool>();
        public double DifficultyWeight => Throw<double>();
        public double SkullWeight => Throw<double>();
        public int OwnSkulls => Throw<int>();
        public int EliteOwnSkulls => Throw<int>();
        public string SourceName => Throw<string>();
        public void SetRegistered(BossType boss) => Throw<int>();
        public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel) => Throw<int>();
    }

    /// <summary>A good boss whose <c>IsAvailable</c> throws</summary>
    private sealed class ShakyAvailability(StubBoss inner) : IBossDefinition
    {
        public string BossName => inner.BossName;
        public BossType Host => inner.Host;
        public int ApiVersion => inner.ApiVersion;
        public string MinCbcVersion => inner.MinCbcVersion;
        public IReadOnlyList<int> TierHealth => inner.TierHealth;
        public IReadOnlyList<int> EliteTierHealth => inner.EliteTierHealth;
        public IReadOnlyList<float> TierSpeed => inner.TierSpeed;
        public IReadOnlyList<float> EliteTierSpeed => inner.EliteTierSpeed;
        public bool IsAvailable => throw new InvalidOperationException("Can't tell");
        public double DifficultyWeight => inner.DifficultyWeight;
        public double SkullWeight => inner.SkullWeight;
        public int OwnSkulls => inner.OwnSkulls;
        public int EliteOwnSkulls => inner.EliteOwnSkulls;
        public string SourceName => inner.SourceName;
        public void SetRegistered(BossType boss) => inner.SetRegistered(boss);
        public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel) => inner.AddToGameModel(gameModel);
    }
}

/// <summary>
/// The models of the bosses on a list: each boss is asked in name order, a boss that is off still gets its models (the
/// Boss Creator reads them), and one that throws is skipped without stopping the others
/// </summary>
public class BossApiModelsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var api = new BossApi(new BossRegistry());
        var asked = new List<string>();
        var bravo = new StubBoss {BossName = "Bravo", ModelsToAdd = 4, IsAvailable = false, OnModels = boss => asked.Add(boss.BossName)};
        var broken = new StubBoss {BossName = "Charlie", ThrowOnModels = true, OnModels = boss => asked.Add(boss.BossName)};
        var alpha = new StubBoss {BossName = "Alpha", ModelsToAdd = 3, OnModels = boss => asked.Add(boss.BossName)};
        foreach (var boss in new[] {bravo, broken, alpha}) Assert(api.Register(boss, "2.17.0"), $"{boss.BossName} is added");

        var added = api.AddModelsTo(Il2CppAssets.Scripts.Unity.Game.instance.model);
        AssertEquals(string.Join(",", asked), "Alpha,Bravo,Charlie", "Asked in name order, whatever the registration order");
        AssertEquals(added, 7, "A boss that throws doesn't stop the others, and one that is off still gets its models");
        yield break;
    }
}
