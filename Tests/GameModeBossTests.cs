using System;
using System.Collections;
using System.Linq;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The game modes opened for boss games in #354: the tiers come on their rounds, the game is won after the last one,
/// and Retry From Checkpoint brings tier 1 back
/// </summary>
public abstract class GameModeBossTest : ContinueTestBase
{
    protected abstract string Mode { get; }

    protected const int StartCash = 5000;

    protected IEnumerator StartInMode(BossOptions options, int startRound)
    {
        var dcm = Challenge(startRound).Build();
        dcm.mode = Mode;
        // Not Deflation's own $20 000, so a forced start cash would show; and the player's Double Cash left out
        dcm.startRules.cash = StartCash;
        dcm.disableDoubleCash = true;
        AssertEquals(Menus.BossEditorSection.PlayProblem(dcm, options), null, $"Play in {Mode}");
        yield return StartCustomGame(options, dcm);
        AssertEquals(InGameData.CurrentGame.selectedMode, Mode, "Mode of the game");
    }

    /// <summary>The type of the round manager the match's spawner plays its rounds with</summary>
    protected static string RoundManager() =>
        InGame.instance.bridge.Simulation.map.spawner.roundManager?.GetIl2CppType().Name ?? "none";

    /// <summary>
    /// Plays with a tower that pops everything until the game is won. Returns the round each tier arrived on, as the
    /// spawner had sent it (<c>spawnedRound</c>, from 1), and checks there is never more than one boss on the map.
    /// </summary>
    protected IEnumerator WinWithStrongTower(BossOptions options, Action<int[]> arrived)
    {
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        bridge.SetFastForward(true);
        var rounds = new int[options.Tiers];
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.gameWon)
        {
            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > BossNotDefeatedTest.TimeoutSeconds)
                Fail($"Not won after {BossNotDefeatedTest.TimeoutSeconds}s: round {bridge.GetCurrentRound() + 1}, " +
                     $"tiers {CustomBossState.HighestDefeatedTier}");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            NoAutoPlay();

            var bosses = InGame.instance.GetBloons().Count(b => b.bloonModel.isBoss);
            Assert(bosses <= 1, $"{bosses} bosses on the map on round {bridge.GetCurrentRound() + 1}");
            if (spawner.bossBloonManager.CurrentBoss is { } boss && TierMath.TierOf(boss.bloonModel.id) is var tier &&
                tier >= 1 && tier <= rounds.Length && rounds[tier - 1] == 0)
            {
                rounds[tier - 1] = spawner.spawnedRound + 1;
                Log($"tier {tier} arrived: spawned round {rounds[tier - 1]}, shown round {bridge.GetCurrentRound() + 1}");
            }
            yield return new WaitForSecondsRealtime(0.1f);
        }
        AssertEquals(CustomBossState.HighestDefeatedTier, options.Tiers, "Defeated tiers when the game is won");
        arrived(rounds);
    }

    /// <summary>A second game of the setup, lost without towers, then retried from tier 1's checkpoint</summary>
    protected IEnumerator LoseAndRetryFromCheckpoint(BossOptions options, int startRound, Action check)
    {
        yield return StartInMode(options, startRound);
        BossDefeatScreen? screen = null;
        yield return LoseAndOpenDefeatScreen(found => screen = found);
        Assert(screen!.retryButton.gameObject.activeSelf, "Retry Last Round is offered");
        Assert(screen.continueButton.gameObject.activeSelf, "Retry From Checkpoint is offered");
        Assert(Store.Exists, "The lost game is kept to continue");
        var first = options.EffectiveSpawnRounds[0];
        screen.continueButton.onClick.Invoke();
        yield return WaitForResume();
        AssertEquals(InGame.instance.bridge.GetCurrentRound() + 1, first, "Round after Retry From Checkpoint");
        AssertCustomGame(options);
        AssertEquals(CustomBossState.HighestDefeatedTier, 0, "Defeated tiers after Retry From Checkpoint");
        check();
        yield return ToMainMenu();
    }
}

/// <summary>
/// Deflation (#354): the challenge's start round and cash stay (no forced round 31 or $20 000), there is no income
/// at all, the tiers come on their rounds and the game ends 20 rounds after the last one
/// </summary>
[FullSuiteOnly("plays and loses Deflation boss games (about 1.5 min)")]
public class DeflationBossTest : GameModeBossTest
{
    protected override string Mode => "Deflation";

    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 2, SpawnRounds = "40, 42"};
        yield return StartInMode(options, 39);
        var bridge = InGame.instance.bridge;
        AssertEquals(bridge.GetCurrentRound() + 1, 39, "Start round");
        var cash = Math.Round(bridge.GetCash());
        AssertEquals(cash, (double) StartCash, "Starting cash: the challenge's, not Deflation's own");
        AssertEquals(bridge.Simulation.map.spawner.endRound + 1, TierMath.EndRound(options.EffectiveSpawnRounds), "End round");

        int[] arrived = [];
        yield return WinWithStrongTower(options, rounds => arrived = rounds);
        AssertEquals(TierMath.FormatRounds(arrived), TierMath.FormatRounds(options.EffectiveSpawnRounds), "Rounds the tiers came on");
        AssertEquals(Math.Round(bridge.GetCash()), cash, "Cash after the game: Deflation pays nothing, not even for bosses");
        yield return ToMainMenu();
        CustomBossState.Clear();

        yield return LoseAndRetryFromCheckpoint(options, 39,
            () => AssertEquals(Math.Round(InGame.instance.bridge.GetCash()), cash, "Cash after Retry From Checkpoint"));
    }
}

/// <summary>
/// Apopalypse (#354) plays its own random rounds, Boss Event Rounds or not: no round set is merged in, so its spawner
/// keeps the FreeplayRoundManager. The tiers come with their rounds' waves, one boss at a time.
/// </summary>
[FullSuiteOnly("plays and loses Apopalypse boss games (about 1.5 min)")]
public class ApopalypseBossTest : GameModeBossTest
{
    protected override string Mode => BossOptions.ApopalypseMode;

    private const string RandomRounds = "FreeplayRoundManager";

    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 3, SpawnRounds = "40, 42, 44", BossEventRounds = true};
        yield return StartInMode(options, 39);
        AssertEquals(RoundManager(), RandomRounds, "Apopalypse plays its random rounds with Boss Event Rounds on");
        var roundSets = InGameData.CurrentGame.dcModel.roundSets;
        Assert(roundSets == null || !roundSets.Contains(options.BaseEventRoundSet), "No boss round set is merged in");

        int[] arrived = [];
        yield return WinWithStrongTower(options, rounds => arrived = rounds);
        AssertEquals(TierMath.FormatRounds(arrived), TierMath.FormatRounds(options.EffectiveSpawnRounds), "Rounds the tiers came on");
        yield return ToMainMenu();
        CustomBossState.Clear();

        yield return LoseAndRetryFromCheckpoint(options, 39,
            () => AssertEquals(RoundManager(), RandomRounds, "Random rounds after Retry From Checkpoint"));
    }
}

/// <summary>
/// Apopalypse starts a round without waiting for the last one, so tier 2's round could start with tier 1 still on the
/// map; the game then skipped tier 2 for good (#354). The skip is made here by hiding tier 2's round from the game
/// until it has passed: tier 2 must come on the next round that starts, alone.
/// </summary>
[FullSuiteOnly("plays an Apopalypse boss game past a skipped tier (about 30 s)")]
public class MissedTierTest : GameModeBossTest
{
    protected override string Mode => BossOptions.ApopalypseMode;

    private const float TimeoutSeconds = 60;

    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 2, SpawnRounds = "40, 42"};
        yield return StartInMode(options, 39);
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        var manager = spawner.bossBloonManager;
        bridge.SetFastForward(true);

        // Tier 1 comes on 40 and is beaten; its 3 s of invulnerability are waited out by hitting until it goes
        var start = Time.realtimeSinceStartup;
        while (CustomBossState.HighestDefeatedTier < 1)
        {
            if (Time.realtimeSinceStartup - start > TimeoutSeconds) Fail($"Tier 1 was not beaten: round {bridge.GetCurrentRound() + 1}");
            Step(bridge);
            if (manager.CurrentBoss is { } boss && boss.health > 0) Hit(boss);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        // Tier 2's round is hidden from the game until round 42 has started without it
        var tier2 = manager.spawnRounds[1];
        manager.spawnRounds[1] = 98;
        start = Time.realtimeSinceStartup;
        while (spawner.spawnedRound < tier2)
        {
            if (Time.realtimeSinceStartup - start > TimeoutSeconds) Fail($"Round 42 never started: {spawner.spawnedRound + 1}");
            Step(bridge);
            yield return new WaitForSecondsRealtime(0.1f);
        }
        Assert(manager.CurrentBoss == null, "Tier 2 came on round 42 although the game didn't know its round");
        manager.spawnRounds[1] = tier2;
        var skippedOn = spawner.spawnedRound + 1;

        start = Time.realtimeSinceStartup;
        while (manager.CurrentBoss == null)
        {
            if (Time.realtimeSinceStartup - start > TimeoutSeconds) Fail($"Tier 2 never came: round {spawner.spawnedRound + 1}");
            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            Step(bridge);
            yield return new WaitForSecondsRealtime(0.1f);
        }
        AssertEquals(TierMath.TierOf(manager.CurrentBoss.bloonModel.id), 2, "Tier of the boss that came");
        AssertEquals(spawner.spawnedRound + 1, skippedOn + 1, "Round tier 2 came on: the next one after its own");
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(InGame.instance.GetBloons().Count(b => b.bloonModel.isBoss), 1, "Bosses on the map");
        yield return ToMainMenu();
    }

    private static void Step(Il2CppAssets.Scripts.Unity.Bridge.UnityToSimulation bridge)
    {
        if (!bridge.AreRoundsActive()) bridge.StartRound();
        NoAutoPlay();
        foreach (var bloon in InGame.instance.GetBloons().ToArray())
        {
            if (!bloon.bloonModel.isBoss && !bloon.bloonModel.isBossSegment) bloon.Destroy();
        }
    }

    private static void Hit(Il2CppAssets.Scripts.Simulation.Bloons.Bloon boss)
    {
        boss.ClearArmour();
        boss.Damage(boss.bloonModel.maxHealth * 2f, null, false, false, false, null, Il2Cpp.BloonProperties.None,
            Il2Cpp.BloonProperties.None, false, false, true, false, new Il2CppSystem.Nullable<int>());
    }
}
