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
    /// <param name="attempts">
    /// How many games may be lost without a checkpoint to go back to. In Apopalypse rounds overlap, and now and then the game is lost in
    /// tier 1's round itself, which Retry Last Round goes back to
    /// </param>
    protected IEnumerator LoseAndRetryFromCheckpoint(BossOptions options, int startRound, Action check, int attempts = 1)
    {
        BossDefeatScreen? screen = null;
        for (var attempt = 1; ; attempt++)
        {
            yield return StartInMode(options, startRound);
            yield return LoseAndOpenDefeatScreen(found => screen = found);
            Assert(screen!.retryButton.gameObject.activeSelf, "Retry Last Round is offered");
            if (screen.continueButton.gameObject.activeSelf) break;
            if (attempt == attempts) Fail($"Retry From Checkpoint isn't offered, in {attempts} lost game(s)");
            Log($"attempt {attempt}: lost on round {InGame.instance.bridge.GetCurrentRound() + 1} without a checkpoint, played again");
            yield return ToMainMenu();
            CustomBossState.Clear();
        }

        Assert(Store.Exists, "The lost game is kept to continue");
        // The round before tier 1's when that one ended before the round ahead of it, as in Apopalypse: it has no save then
        var first = CustomBossRetries.SaveFor(options.EffectiveSpawnRounds[0]) != null ? options.EffectiveSpawnRounds[0] : startRound;
        if (first == startRound) Log($"no save resumes on round {options.EffectiveSpawnRounds[0]}: round {first} stands in for it");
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
[FullSuiteOnly("plays and loses Deflation boss games")]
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
[FullSuiteOnly("plays and loses Apopalypse boss games")]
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
            () => AssertEquals(RoundManager(), RandomRounds, "Random rounds after Retry From Checkpoint"), attempts: 3);
    }
}

/// <summary>
/// Apopalypse starts a round without waiting for the last one, so tier 2's round could start with tier 1 still on the
/// map; the game then skipped tier 2 for good (#354). The skip is made here by hiding tier 2's round from the game
/// until that round has started. Tier 2 must then come, alone: at once when tier 1 is beaten after its round started,
/// and on the next round that starts when tier 1 was beaten before it.
/// </summary>
[FullSuiteOnly("plays two Apopalypse boss games past a skipped tier")]
public class MissedTierTest : GameModeBossTest
{
    protected override string Mode => BossOptions.ApopalypseMode;

    private const float TimeoutSeconds = 60;

    private static readonly BossOptions Options = new() {Tiers = 2, SpawnRounds = "40, 42"};

    protected override IEnumerator Run()
    {
        // Apopalypse's next round can start while tier 1 lies dying, and the game ends the match then although a player
        // could not be there (the match would have ended at tier 2's own round). That is 1 game in 40, so such a game is
        // played again, up to three times, and said so in the log (#482)
        for (var attempt = 1; ; attempt++)
        {
            lostWhileDying = false;
            yield return BeatenAfterItsRound();
            if (!lostWhileDying) break;
            if (attempt == 3) Fail("The round was lost three times to one that started while tier 1 lay dying");
            Log($"attempt {attempt}: the round was lost to one that started while tier 1 lay dying, played again");
            yield return ToMainMenu();
            CustomBossState.Clear();
        }

        yield return ToMainMenu();
        CustomBossState.Clear();
        yield return BeatenBeforeItsRound();
        yield return ToMainMenu();
    }

    private bool lostWhileDying;

    /// <summary>Tier 1 still lives as round 42 starts and is beaten in it: tier 2 comes at once, on round 42</summary>
    private IEnumerator BeatenAfterItsRound()
    {
        yield return StartInMode(Options, 39);
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        var manager = spawner.bossBloonManager;
        bridge.SetFastForward(true);

        yield return WaitUntil(() => manager.CurrentBoss != null, "Tier 1 never came");
        var tier2 = HideRound(manager);
        yield return WaitUntil(() => spawner.spawnedRound >= tier2, "Round 42 never started");
        Assert(manager.CurrentBoss is { } alive && TierMath.TierOf(alive.bloonModel.id) == 1 && alive.health > 0,
            "Tier 1 is alive as round 42 starts");
        var round = spawner.spawnedRound;

        // Hit until it is beaten. Its round is back for the hit that does it only: with the round back and tier 1 still
        // alive, as after a hit that didn't land, the game ends the match.
        // At the tests' fast forward a frame of the test is 60 of the game's: Apopalypse's next round, short as a random
        // round can be, sent its bloons and cost all 5000 lives between two looks while tier 1 lay dying (#482)
        bridge.SetFastForward(false);
        var misses = 0;
        yield return WaitUntil(() =>
        {
            if (manager.CurrentBoss is not { } boss || boss.health <= 0) return true;
            manager.spawnRounds[1] = tier2;
            round = spawner.spawnedRound;
            Hit(boss);
            if (boss.health <= 0) return true;
            manager.spawnRounds[1] = HiddenRound;
            misses++;
            return false;
        }, "Tier 1 was not beaten", watch: true);
        Log($"tier 1 beaten on round {round + 1}, after {misses} hits that didn't");
        // Tier 2 comes once tier 1 has left the map, on the round being sent then: the one it was beaten in, or a later one
        // when a short round of Apopalypse's ended and the next began while tier 1 still lay dying (#482)
        var lastWithTier1 = round;
        var lastState = "";
        yield return WaitUntil(() =>
        {
            var state = $"round sent {spawner.spawnedRound + 1}, boss {(manager.CurrentBoss is { } b ? $"{b.bloonModel.id} health {b.health} destroyed {b.IsDestroyed}" : "none")}, tiers beaten {CustomBossState.HighestDefeatedTier}, current tier {manager.currentBossTier}, tier 2 round {manager.spawnRounds[1] + 1}, lives {bridge.GetHealth()}, game over {bridge.Simulation.GameOver}";
            if (state != lastState) Log("after the hit: " + (lastState = state));
            if (manager.CurrentBoss is not { } boss) return false;
            if (TierMath.TierOf(boss.bloonModel.id) != 2)
            {
                lastWithTier1 = spawner.spawnedRound;
                return false;
            }
            return true;
        }, "Tier 2 never came", watch: true, lostIsFine: () => manager.CurrentBoss is { } dying && dying.health <= 0 && TierMath.TierOf(dying.bloonModel.id) == 1);
        if (lostWhileDying) yield break;
        // Tier 1 left the map and the next round began between two looks: tier 2 then rightly came on that round, as when its
        // own is missed, but the round this test is about was not played. It is played again, as when lost (#482)
        if (spawner.spawnedRound != lastWithTier1 && lastWithTier1 == round)
        {
            lostWhileDying = true;
            yield break;
        }
        if (lastWithTier1 != round) Log($"tier 1 was still on the map as round {lastWithTier1 + 1} began");
        AssertEquals(spawner.spawnedRound, lastWithTier1, "Round being sent when tier 2 came: the last one tier 1 was on the map in");
        yield return OneBoss();
    }

    /// <summary>Tier 1 is beaten before round 42, which starts without tier 2: it comes on the next round, 43</summary>
    private IEnumerator BeatenBeforeItsRound()
    {
        yield return StartInMode(Options, 39);
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        var manager = spawner.bossBloonManager;
        bridge.SetFastForward(true);

        // Hit until it goes: its 3 s of invulnerability are waited out
        yield return WaitUntil(() =>
        {
            if (manager.CurrentBoss is { } boss && boss.health > 0) Hit(boss);
            return CustomBossState.HighestDefeatedTier >= 1;
        }, "Tier 1 was not beaten");
        var tier2 = HideRound(manager);
        yield return WaitUntil(() => spawner.spawnedRound >= tier2, "Round 42 never started");
        Assert(manager.CurrentBoss == null, "Tier 2 came on round 42 although the game didn't know its round");
        manager.spawnRounds[1] = tier2;
        var skippedOn = spawner.spawnedRound;

        yield return WaitUntil(() => manager.CurrentBoss != null, "Tier 2 never came");
        AssertEquals(TierMath.TierOf(manager.CurrentBoss!.bloonModel.id), 2, "Tier of the boss that came");
        AssertEquals(spawner.spawnedRound, skippedOn + 1, "Round tier 2 came on: the next one after its own");
        yield return OneBoss();
    }

    /// <summary>A round the match doesn't get to</summary>
    private const int HiddenRound = 98;

    /// <summary>Hides tier 2's round from the game; returns it, as the game counts rounds</summary>
    private static int HideRound(Il2CppAssets.Scripts.Simulation.Track.BossBloonManager manager)
    {
        var round = manager.spawnRounds[1];
        manager.spawnRounds[1] = HiddenRound;
        return round;
    }

    private IEnumerator OneBoss()
    {
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(InGame.instance.GetBloons().Count(b => b.bloonModel.isBoss), 1, "Bosses on the map");
    }

    /// <summary>
    /// Plays on, with rounds started and other bloons cleared, until <paramref name="done"/>. <paramref name="watch"/>
    /// looks every frame and starts no round: in the tests' fast forward a tenth of a second is 60 simulation frames, in
    /// which a round could start and be taken for the one the boss came on
    /// </summary>
    private IEnumerator WaitUntil(Func<bool> done, string failure, bool watch = false, Func<bool>? lostIsFine = null)
    {
        var bridge = InGame.instance.bridge;
        var start = Time.realtimeSinceStartup;
        // The match as of the look before, which still has what it was lost to
        var before = "nothing yet";
        while (!done())
        {
            if (bridge.Simulation.GameOver)
            {
                if (lostIsFine?.Invoke() == true)
                {
                    lostWhileDying = true;
                    yield break;
                }

                Fail($"{failure}: lost with round {bridge.Simulation.map.spawner.spawnedRound + 1} sent. Before: {before}. After: {State()}");
            }

            if (Time.realtimeSinceStartup - start > TimeoutSeconds)
                Fail($"{failure}: round {bridge.Simulation.map.spawner.spawnedRound + 1}, tiers {CustomBossState.HighestDefeatedTier}");
            if (!watch && !bridge.AreRoundsActive()) bridge.StartRound();
            NoAutoPlay();
            before = State();
            foreach (var bloon in InGame.instance.GetBloons().ToArray())
            {
                if (!bloon.bloonModel.isBoss && !bloon.bloonModel.isBossSegment) bloon.Destroy();
            }
            yield return watch ? null : new WaitForSecondsRealtime(0.1f);
        }
    }

    /// <summary>What a lost match is explained with: lives, rounds, tiers and the bloons on the map</summary>
    private static string State()
    {
        var spawner = InGame.instance.bridge.Simulation.map.spawner;
        var bloons = InGame.instance.GetBloons().ToArray()
            .GroupBy(bloon => bloon.bloonModel.isBoss
                ? $"{bloon.bloonModel.id} with {bloon.health} health at {bloon.distanceTraveled:0}"
                : bloon.bloonModel.id)
            .Select(group => $"{group.Count()} {group.Key}");
        return $"{InGame.instance.GetHealth()} lives, round {spawner.spawnedRound + 1} sent, " +
               $"{CustomBossState.HighestDefeatedTier} tiers beaten, on the map: {string.Join(", ", bloons)}";
    }

    private static void Hit(Il2CppAssets.Scripts.Simulation.Bloons.Bloon boss)
    {
        boss.ClearArmour();
        boss.Damage(boss.bloonModel.maxHealth * 2f, null, false, false, false, null, Il2Cpp.BloonProperties.None,
            Il2Cpp.BloonProperties.None, false, false, true, false, new Il2CppSystem.Nullable<int>());
    }
}
