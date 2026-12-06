using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Hooks for the tests of the boss hooks (#370): they count what they are called with, and throw where they are told to.
/// <see cref="BossHooks.Override"/> gives them to the test boss, so a real boss's game runs through them without a second
/// boss on the list.
/// </summary>
internal sealed class CountingHooks : IBossHooks
{
    public readonly List<string> Calls = [];
    public readonly List<int> SpawnTiers = [];
    public readonly List<int> DefeatedTiers = [];
    public readonly List<int> LeakedTiers = [];
    public int Ticks;
    public int TicksWithBoss;
    public float MostHealthLost;
    public long LastFrame = -1;
    public bool FramesGoUp = true;
    public bool OwnBossWasCurrent = true;
    public int MatchStarts;
    public int MatchEnds;
    public int OwnedLeaks;
    public bool HandleOwnedLeaks;
    public HashSet<string> Throwing { get; } = [];
    public HashSet<string> Owns { get; } = [];

    public IReadOnlyCollection<string> OwnedBloonIds => Owns;

    private void Enter(string hook)
    {
        Calls.Add(hook);
        if (Throwing.Contains(hook)) throw new InvalidOperationException($"{hook} throws");
    }

    public void OnMatchStart(BossMatchContext context)
    {
        MatchStarts++;
        Enter(nameof(OnMatchStart));
    }

    public void OnMatchEnd(BossMatchContext context)
    {
        MatchEnds++;
        Enter(nameof(OnMatchEnd));
    }

    public void OnTick(BossTickContext context)
    {
        Ticks++;
        if (context.OwnBoss != null)
        {
            TicksWithBoss++;
            MostHealthLost = Math.Max(MostHealthLost, context.HealthLost);
            OwnBossWasCurrent &= context.CurrentBoss != null && context.CurrentBoss.Pointer == context.OwnBoss.Pointer && context.Tier > 0;
        }

        if (context.Frame < LastFrame) FramesGoUp = false;
        LastFrame = context.Frame;
        if (Throwing.Contains(nameof(OnTick))) throw new InvalidOperationException("OnTick throws");
    }

    public void OnSpawn(BossTierContext context)
    {
        SpawnTiers.Add(context.Tier);
        Enter(nameof(OnSpawn));
    }

    public void OnTierDefeated(BossTierContext context)
    {
        DefeatedTiers.Add(context.Tier);
        Enter(nameof(OnTierDefeated));
    }

    public void OnLeak(BossTierContext context)
    {
        LeakedTiers.Add(context.Tier);
        Enter(nameof(OnLeak));
    }

    public bool OnOwnedBloonLeaked(OwnedBloonContext context)
    {
        OwnedLeaks++;
        Enter(nameof(OnOwnedBloonLeaked));
        return HandleOwnedLeaks;
    }
}

/// <summary>Base of the tests of the hooks: the test boss's hooks are the test's counting ones until it is over</summary>
public abstract class BossHooksTest : BossApiTest
{
    internal CountingHooks Hooks { get; } = new();

    protected sealed override IEnumerator RunOn()
    {
        var boss = TestBoss;
        BossHooks.Override = asked => asked == boss ? Hooks : null;
        BossHooks.ForgetTold();
        try
        {
            yield return RunWithHooks();
        }
        finally
        {
            BossHooks.Override = null;
        }
    }

    protected abstract IEnumerator RunWithHooks();

    protected static Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel WeakDcm()
    {
        var dcm = BaseDcm();
        dcm.startRules.round = 39;
        dcm.startRules.lives = dcm.startRules.maxLives = 5000;
        dcm.bloonModifiers.healthMultipliers.boss = 0.05f;
        dcm.disableMK = true;
        return dcm;
    }

    /// <summary>Plays with a strong tower until the game is won</summary>
    protected IEnumerator PlayToVictory(int tiers)
    {
        var bridge = InGame.instance.bridge;
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.gameWon)
        {
            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > 300) Fail("No victory after 300s");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            yield return null;
        }

        AssertEquals(CustomBossState.HighestDefeatedTier, tiers, "Every tier was defeated");
    }
}

/// <summary>
/// A whole game with the test boss through its hooks: the match is started and ended once, every frame is ticked in order
/// with the boss's health, each tier spawns and is beaten, and a bloon the boss owns that leaks is its to deal with
/// </summary>
public class BossHooksGameTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = TestBoss, Tiers = 2, SpawnRounds = "40,42"};
        Hooks.Owns.Add("Moab");
        Hooks.HandleOwnedLeaks = true;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), options));
        AssertEquals(Hooks.MatchStarts, 1, "The match start came once");
        AssertEquals(BossHooks.ActiveBosses.Count, 1, "The test boss is the one boss in the match");

        // A bloon the boss owns leaks: it said it dealt with it, so no lives are lost
        InGame.instance.SpawnBloons("Moab", 1, 0);
        yield return WaitFor(() => InGame.instance.GetBloons().Any(bloon => bloon.bloonModel.id == "Moab"), "An owned bloon", 5);
        var lives = InGame.instance.GetHealth();
        InGame.instance.GetBloons().First(bloon => bloon.bloonModel.id == "Moab").Leaked();
        yield return null;
        AssertEquals(Hooks.OwnedLeaks, 1, "The boss was told its owned bloon leaked");
        AssertEquals(InGame.instance.GetHealth(), lives, "A leak the boss dealt with costs no lives, and the held up lives are put back");

        // And when it says it did not, the game takes its lives
        Hooks.HandleOwnedLeaks = false;
        InGame.instance.SpawnBloons("Moab", 1, 0);
        yield return WaitFor(() => InGame.instance.GetBloons().Any(bloon => bloon.bloonModel.id == "Moab"), "A second owned bloon", 5);
        lives = InGame.instance.GetHealth();
        InGame.instance.GetBloons().First(bloon => bloon.bloonModel.id == "Moab").Leaked();
        yield return null;
        AssertEquals(Hooks.OwnedLeaks, 2, "The boss was told again");
        // Leaked() on a bloon doesn't take lives when called by hand, so the lives themselves can't tell the two apart; what
        // can be seen is that the lives held up for the leak are put back, never left a billion too high
        AssertEquals(InGame.instance.GetHealth(), lives, "The lives are as they were after a leak the boss left alone");

        yield return PlayToVictory(2);

        AssertEquals(string.Join(",", Hooks.SpawnTiers), "1,2", "Each tier spawned once, in order");
        AssertEquals(string.Join(",", Hooks.DefeatedTiers), "1,2", "Each tier was beaten once, in order");
        AssertEquals(Hooks.LeakedTiers.Count, 0, "Nothing leaked");
        Assert(Hooks.Ticks > 100, $"Every frame was ticked: {Hooks.Ticks}");
        Assert(Hooks.TicksWithBoss > 0, "The boss was on the map in some frames");
        Assert(Hooks.TicksWithBoss < Hooks.Ticks, "And the frames without it were ticked too");
        Assert(Hooks.FramesGoUp, "The frames never go back");
        Assert(Hooks.OwnBossWasCurrent, "OwnBoss is the current boss, with its tier");
        Assert(Hooks.MostHealthLost > 0, "A hit shows as health lost since the last frame");
        AssertEquals(Hooks.MatchEnds, 0, "The match isn't over yet");

        yield return ToMainMenu();
        AssertEquals(Hooks.MatchEnds, 1, "Back at the main menu the match is over");
        AssertEquals(BossHooks.ActiveBosses.Count, 0, "No boss is in a match after it");
        Assert(CustomBossChallenge.UpdateTicks.ContainsKey("Boss TestBoss"), "The boss's frame time is counted");
    }
}

/// <summary>
/// A boss whose hooks throw: every hook is guarded, the game is still won, the other bosses and the match are not
/// stopped, and each hook is logged once however often it throws
/// </summary>
public class BossHooksThrowingTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        foreach (var hook in new[] {"OnMatchStart", "OnMatchEnd", "OnTick", "OnSpawn", "OnTierDefeated"}) Hooks.Throwing.Add(hook);
        var options = new BossOptions {Boss = TestBoss, Tiers = 2, SpawnRounds = "40,42"};
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), options));
        yield return PlayToVictory(2);
        yield return ToMainMenu();

        AssertEquals(string.Join(",", Hooks.DefeatedTiers), "1,2", "OnTierDefeated was called for both tiers, though it threw");
        Assert(Hooks.Ticks > 100, "OnTick went on after it threw");
        AssertEquals(Hooks.MatchEnds, 1, "OnMatchEnd was called, though it threw");
        var told = BossHooks.ToldKeys.Where(key => key.StartsWith("TestBoss/")).OrderBy(key => key).ToArray();
        AssertEquals(string.Join(",", told), "TestBoss/OnMatchEnd,TestBoss/OnMatchStart,TestBoss/OnSpawn,TestBoss/OnTick,TestBoss/OnTierDefeated",
            "Each hook that threw was logged, once");
    }
}

/// <summary>
/// A boss that leaves the map with health left has leaked: its OnLeak is called, not OnTierDefeated, and the tier isn't
/// beaten
/// </summary>
public class BossHooksLeakTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "40"};
        var dcm = WeakDcm();
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        var bridge = InGame.instance.bridge;
        var manager = bridge.Simulation.map.spawner.bossBloonManager;
        bridge.SetFastForward(true);
        bridge.StartRound();
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss arriving", 90);
        // Crossing the whole map takes minutes: it leaks the way the game takes a boss off the map when it gets to the end
        manager.CurrentBoss!.Leaked();
        yield return WaitFor(() => Hooks.LeakedTiers.Count > 0, "The boss leaking", 20);
        AssertEquals(string.Join(",", Hooks.LeakedTiers), "1", "OnLeak came for tier 1");
        AssertEquals(Hooks.DefeatedTiers.Count, 0, "A leak is not a defeat");
        AssertEquals(CustomBossState.HighestDefeatedTier, 0, "The tier isn't beaten");
        Assert(!bridge.Simulation.gameWon, "A boss that leaked doesn't win the game");
        yield return ToMainMenu();
    }
}

/// <summary>
/// Without a boss of its own with hooks in the match, nothing is called and nothing is held: a normal Boss Challenge, and a
/// custom game of a game boss
/// </summary>
public class BossHooksOffTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = BossType.Lych, Tiers = 1, SpawnRounds = "40"};
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), options));
        AssertEquals(BossHooks.ActiveBosses.Count, 0, "A game boss's match has no boss with hooks");
        Assert(!BossHooks.HasOwned, "Nothing is owned");
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(Hooks.Calls.Count + Hooks.Ticks, 0, "The test boss's hooks were not called in a match without it");
        yield return ToMainMenu();
    }
}
