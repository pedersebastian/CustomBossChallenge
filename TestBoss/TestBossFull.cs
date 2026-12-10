using System;
using System.Collections.Generic;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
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

    public static void Forget()
    {
        Leaks = ModelChanges = FramesInMatch = FramesAfterMatch = Spawned = PlacedAhead = 0;
        Resumed = null;
    }

    public override string? SetupProblem(BossSetup setup) =>
        setup.Tiers > MaxTiers ? $"{BossName} plays at most {MaxTiers} tiers" : null;

    public override void OnMatchStart(BossMatchContext context)
    {
        Resumed = context.ResumedState;
        Spawned = int.TryParse(context.ResumedState, out var spawned) ? spawned : 0;
    }

    /// <summary>How many minions <see cref="OnSpawn"/> got onto the track ahead of the boss with <c>SpawnOwned</c> (#447)</summary>
    public static int PlacedAhead { get; private set; }

    public override void OnSpawn(BossTierContext context)
    {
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

    public override bool IsAvailable => Environment.GetEnvironmentVariable(SwitchVariable) == "1";

    public override string? RoundSetJson =>
        $"{{\"rounds\":[{{\"roundNumber\":{OwnRound},\"addToRound\":false,\"bloonGroups\":" +
        $"[{{\"bloon\":\"{OwnRoundBloon}\",\"count\":{OwnRoundCount},\"start\":0,\"duration\":3}}]}}]}}";

    protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
    {
        foreach (var model in base.CreateModels(gameModel))
        {
            model.leakDamage = LeakDamage;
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
    }

    public override IReadOnlyCollection<string> OwnedBloonIds => [Minion];

    public override bool OnOwnedBloonLeaked(OwnedBloonContext context)
    {
        Leaks++;
        return true;
    }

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
