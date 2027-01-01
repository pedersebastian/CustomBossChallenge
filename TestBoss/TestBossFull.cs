using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// A boss that goes beyond the defaults (#391): its own models and a minion, its own rounds, a change to the match, a look on the map, frames
/// after the match and a leak it deals with. These are the paths another author's boss takes, which the plain
/// <see cref="TestBossDefinition"/> doesn't. What it was asked is counted for <see cref="TestBossFullGameTest"/>.
/// </summary>
public sealed class TestBossFull : ModCustomBoss
{
    /// <summary>Set to 1 by its test only: a switch of its own, so the other tests' lists don't have this boss</summary>
    public const string SwitchVariable = "CBC_TESTBOSS_FULL";

    public const string Minion = "TestBossFullMinion";

    /// <summary>A copy of a boss it sends in, in the matches of a test that adds the model with <see cref="ChangeModel"/></summary>
    public const string Called = "TestBossFullCalled";

    public static bool CallsBoss { get; set; }

    /// <summary>The bosses of the game a boss can have as its host, each of which it can send a copy of in, and the boss itself</summary>
    public static readonly string[] CalledOnes = ["Bloonarius", "Lych", "Vortex", "Dreadbloon", "Phayze", "Blastapopoulos", "TestBossFull"];

    public static string CalledOf(string boss) => Called + boss;

    /// <summary>It lets a leak of its own bloons cost what the game takes, and doesn't deal with it</summary>
    public static bool LetsLeaksCost { get; set; }
    public const int LeakDamage = 777;

    /// <summary>What a match with this boss adds to the Dart Monkey's range</summary>
    public const int RangeBonus = 10;
    public const string LookName = "TestBossFullLook";

    /// <summary>A round before the first boss, with a bloon and a count the host's rounds don't have there</summary>
    public const int OwnRound = 30;

    public const string OwnRoundBloon = "Pink";
    public const int OwnRoundCount = 7;

    /// <summary>How many frames after the match it says it is busy</summary>
    public const int LingerFrames = 30;

    public static int MainMenus { get; private set; }
    public static int Leaks { get; private set; }
    public static int ModelChanges { get; private set; }
    public static int FramesInMatch { get; private set; }
    public static int FramesAfterMatch { get; private set; }

    private static GameObject? look;

    public static bool LookShown => look != null && look.activeSelf;

    /// <summary>The most tiers it plays: more is a setup it refuses</summary>
    public const int MaxTiers = 9;

    /// <summary>The tiers of it that spawned in this match, which it saves with each round and gets back after a retry</summary>
    public static int Spawned { get; private set; }

    /// <summary>What the last match start gave back, or null</summary>
    public static string? Resumed { get; private set; }

    /// <summary>
    /// What it was told, in order, for the tests of the API's contracts (#391): "start", "spawn1", "defeated1", "end". A
    /// retry or a continued game is an "end" and then a "start", never the other way
    /// </summary>
    public static List<string> Events { get; } = new();

    /// <summary>The skulls it was told of, as the skull numbers</summary>
    public static List<int> SkullNumbers { get; } = new();

    /// <summary>Each match start: the seed and what <c>RandomAt(7)</c> gave, which a retry and a continued game give again</summary>
    public static List<(int Seed, int Draw)> Draws { get; } = new();

    /// <summary>Each match start: what it was given back, or null</summary>
    public static List<string?> ResumedStates { get; } = new();

    public static int Ticks { get; private set; }

    /// <summary>Whether a tick had an earlier frame than the one before it in the same match</summary>
    public static bool FrameWentBack { get; private set; }

    /// <summary>How many times its <see cref="BossTimer"/>, started in <c>OnTick</c> with <see cref="TimerSeconds"/>, was due</summary>
    public static int TimerFires { get; private set; }

    public const float TimerSeconds = 5;

    /// <summary>The seconds it freezes, and locks the selling of, the towers near it at a skull</summary>
    public const float SkullSeconds = 4;

    /// <summary>The towers it froze and locked at skulls, which the test reads the game's own state of</summary>
    public static List<Tower> TouchedTowers { get; } = new();

    public static int FrozenAtSkull { get; private set; }
    public static int LockedAtSkull { get; private set; }

    /// <summary>What <c>AddDamageModifierForTag</c> changed in the first call and in the second one, which changes nothing</summary>
    public static int ModifiedFirst { get; private set; } = -1;

    public static int ModifiedSecond { get; private set; } = -1;
    public static bool DartHasModifier { get; private set; }
    public const string ModifierName = "TestBossFullAcid";

    /// <summary>
    /// Each match with towers on the map: how many of them were frozen or locked at its first tick that saw them. Before the
    /// match goes on, as a skull the boss passes in it freezes them again.
    /// </summary>
    public static List<int> HeldAtStart { get; } = new();

    /// <summary>Changed by "boss set" in a test. Its health is 0.5 and this times its tables', so 0.5 changes nothing</summary>
    [Tunable] public static float Share { get; set; } = 0.5f;

    /// <summary>What a test adds to the boss's abilities at the next match starts</summary>
    public static Action<BossAbilities>? AddAbilities { get; set; }

    /// <summary>What a test changes in the models of the next matches</summary>
    public static Action<BossModelContext>? ChangeModel { get; set; }

    /// <summary>What a test does with the boss's context at the next match starts</summary>
    public static Action<BossContext>? AtStart { get; set; }

    /// <summary>What <c>OnRoundStart</c> saw: the round, and the tier that was there with it, 0 for none</summary>
    public static List<(int Round, int Tier)> RoundsStarted { get; } = new();

    public override void OnRoundStart(BossMatchContext context) => RoundsStarted.Add((context.Round, context.OwnBoss != null ? context.Tier : 0));

    /// <summary>The minions popped, told by <c>OnOwnedBloonPopped</c></summary>
    public static int Popped { get; private set; }

    /// <summary>Whether it does what it does at a skull also when a paragon makes bosses skip one</summary>
    public static bool NeverSkips { get; set; }

    public override bool IgnoresSkullSkips => NeverSkips;

    /// <summary>Whether nothing slows it, also not an Ice Monkey paragon</summary>
    public static bool NeverSlowed { get; set; }

    public override bool IgnoresSlows => NeverSlowed;

    private bool sawTowers;
    private long lastFrame = -1;
    private readonly BossTimer timer = new();

    public static void Forget()
    {
        Popped = 0;
        Model = null;
        AddAbilities = null;
        AtStart = null;
        Track = null;
        ChangeModel = null;
        NeverSkips = NeverSlowed = CallsBoss = LetsLeaksCost = false;
        Leaks = ModelChanges = FramesInMatch = FramesAfterMatch = Spawned = PlacedAhead = 0;
        Ticks = TimerFires = FrozenAtSkull = LockedAtSkull = 0;
        ModifiedFirst = ModifiedSecond = -1;
        DartHasModifier = FrameWentBack = false;
        Resumed = null;
        Events.Clear();
        ExtraTiersChanged.Clear();
        SkullNumbers.Clear();
        Draws.Clear();
        ResumedStates.Clear();
        TouchedTowers.Clear();
        HeldAtStart.Clear();
        RoundsStarted.Clear();
    }

    public override string? SetupProblem(BossSetup setup) =>
        setup.Tiers > MaxTiers ? $"{BossName} plays at most {MaxTiers} tiers" : null;

    public override void OnMatchStart(BossMatchContext context)
    {
        Events.Add("start");
        Draws.Add((context.Seed, context.RandomAt(7).Next(1_000_000)));
        ResumedStates.Add(context.ResumedState);
        lastFrame = -1;
        sawTowers = false;
        timer.Stop();
        Resumed = context.ResumedState;
        Spawned = int.TryParse(context.ResumedState, out var spawned) ? spawned : 0;
        AddAbilities?.Invoke(context.Abilities);
        AtStart?.Invoke(context);
    }

    /// <summary>How many minions <see cref="OnSpawn"/> got onto the track ahead of the boss with <c>SpawnOwned</c> (#447)</summary>
    public static int PlacedAhead { get; private set; }

    public override void OnMatchEnd(BossMatchContext context) => Events.Add("end");

    public override void OnTierDefeated(BossTierContext context) => Events.Add($"defeated{context.Tier}");

    public override void OnTick(BossTickContext context)
    {
        Ticks++;
        if (context.Frame < lastFrame) FrameWentBack = true;
        lastFrame = context.Frame;
        if (!sawTowers && InGame.instance.GetTowers() is {Count: > 0} towers)
        {
            sawTowers = true;
            HeldAtStart.Add(towers.Count(tower => tower.IsAttackingDisabled || tower.IsSellingBlocked));
        }
        if (context.OwnBoss != null && timer.Every(context.Frame, TimerSeconds)) TimerFires++;
    }

    public override void OnSkull(BossSkullContext context)
    {
        SkullNumbers.Add(context.Skull);
        foreach (var tower in context.TowersNear(context.Bloon, 5000))
        {
            if (context.Freeze(tower, SkullSeconds)) FrozenAtSkull++;
            if (context.LockSelling(tower, SkullSeconds)) LockedAtSkull++;
            TouchedTowers.Add(tower);
        }
    }

    public override void OnSpawn(BossTierContext context)
    {
        Events.Add($"spawn{context.Tier}");
        Spawned++;
        PlacedAhead = context.SpawnOwned(Minion, 2, 20, 60);
    }

    public override string? SaveState(BossMatchContext context) => Spawned.ToString();

    public override string BossName => "TestBossFull";

    public override BossType Host => BossType.Bloonarius;

    public override int ApiVersion => CbcApi.Version;

    public override IReadOnlyList<int> TierHealth => [2000, 4000, 6000, 8000, 10000];

    public override IReadOnlyList<int> EliteTierHealth => [3000, 6000, 9000, 12000, 15000];

    public override IReadOnlyList<float> TierSpeed => [1.0f, 1.1f, 1.2f, 1.3f, 1.4f];

    // Tiers 6-10 (#467): health that is not tier 5's times 1.5 for each tier, and a speed of their own. Elite has no
    // tables, so it gets CBC's rule.
    public override IReadOnlyList<int>? ExtraTierHealth => [12000, 13000, 14000, 15000, 16000];

    public override IReadOnlyList<float>? ExtraTierSpeed => [1.5f, 1.6f, 1.7f, 1.8f, 1.9f];

    public override IReadOnlyList<string>? ExtraTierColours => ["#20E0C0", "#20A0E0", "#4060FF", "#A040FF", "#FF40C0"];

    /// <summary>The extra tiers CBC asked the boss to change</summary>
    public static List<(int Tier, bool Elite)> ExtraTiersChanged { get; } = new();

    public const int ExtraTierLeakDamage = 5000;

    public override void ChangeExtraTier(BossExtraTierContext context)
    {
        ExtraTiersChanged.Add((context.Tier, context.Elite));
        context.Model.leakDamage = ExtraTierLeakDamage + context.StepsAbove5;
    }

    public override bool IsAvailable => Environment.GetEnvironmentVariable(SwitchVariable) == "1";

    public override string? RoundSetJson =>
        $"{{\"rounds\":[{{\"roundNumber\":{OwnRound},\"addToRound\":false,\"bloonGroups\":" +
        $"[{{\"bloon\":\"{OwnRoundBloon}\",\"count\":{OwnRoundCount},\"start\":0,\"duration\":3}}]}}]}}";

    public override IReadOnlyList<string>? BodyColours => ["#12062B", "#7A3CFF", "#F6E9FF"];

    /// <summary>A model of its own for the tests that ask for it; CBC looks at it at the main menu</summary>
    public static string? Model { get; set; }

    public override string? BodyModel => Model;

    /// <summary>Music of its own for the tests that ask for it; the host's otherwise</summary>
    public static Func<int, bool, string?>? Track { get; set; }

    public override string? Music(int tier, bool elite) => Track?.Invoke(tier, elite);

    public override float BodyModelSize(bool elite) => elite ? 80 : 60;

    public override IReadOnlyList<string>? EliteBodyColours => ["#2B0606", "#FF3C3C", "#FFF1E9"];

    protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
    {
        foreach (var model in base.CreateModels(gameModel))
        {
            if (Share > 1) throw new InvalidOperationException("Too much of it");
            model.leakDamage = LeakDamage;
            model.maxHealth = (int) (model.maxHealth * (0.5f + Share));
            // The tag its damage modifier is for
            model.tags = new Il2CppStringArray(model.tags.ToArray().Append(BossName).ToArray());
            model.typedTagsBitmaskInitialized = false;
            yield return model;
        }
    }

    public override int AddToGameModel(GameModel gameModel)
    {
        var added = base.AddToGameModel(gameModel);
        if (gameModel.DoesBloonExist(Minion)) return added;

        var minion = gameModel.GetBloon("Ceramic").Clone().Cast<BloonModel>();
        minion.id = minion.name = minion._name = Minion;
        // Fast, so a test sees it cross the whole map and leak in seconds
        minion.speed = 300;
        minion.speedFrames = minion.speed / 60f;
        return added + AddModel(gameModel, minion);
    }

    public override void ChangeMatchModel(BossModelContext context)
    {
        ModelChanges++;
        context.GameModel.GetTowerFromId("DartMonkey").range += RangeBonus;
        ModifiedFirst = context.AddDamageModifierForTag(tower => tower.baseId == "DartMonkey", ModifierName, BossName, 2f);
        ModifiedSecond = context.AddDamageModifierForTag(tower => tower.baseId == "DartMonkey", ModifierName, BossName, 2f);
        DartHasModifier = context.HasDamageModifier(context.GameModel.GetTowerFromId("DartMonkey"), ModifierName);
        ChangeModel?.Invoke(context);
    }

    public override IReadOnlyCollection<string> OwnedBloonIds => CallsBoss ? [Minion, Called, ..CalledOnes.Select(CalledOf)] : [Minion];

    public override bool OnOwnedBloonLeaked(OwnedBloonContext context)
    {
        Leaks++;
        return !LetsLeaksCost;
    }

    public override void OnOwnedBloonPopped(OwnedBloonContext context) => Popped++;

    public override bool ShowMapLook(BossMapContext context)
    {
        foreach (var effect in context.Effects) effect.SetActive(false);
        if (look == null)
        {
            look = new GameObject(LookName);
            look.transform.SetParent(context.Map, false);
        }

        return true;
    }

    public override void HideMapLook()
    {
        if (look != null) UnityEngine.Object.Destroy(look);
        look = null;
    }

    public override bool OnUpdate(BossFrameContext context)
    {
        if (context.InMatch)
        {
            FramesInMatch++;
            return false;
        }

        return FramesAfterMatch++ < LingerFrames;
    }

    public override void OnMainMenu() => MainMenus++;
}
