using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A beaten boss lies dying, invulnerable, for about a second. Damage that ignores invulnerability starts its dying
/// over, and the game held its round open once more each time but let it go only once: the round never ended and the
/// next tier never came (#355). The round must be held only once, end, and tier 2 come.
/// </summary>
[FullSuiteOnly("plays a boss round and waits for the next tier (about 40 s)")]
public class BossDeathStallTest : ContinueTestBase
{
    private const float StallSeconds = 60;

    /// <summary>How often the dying boss is hit again</summary>
    private const int DyingHits = 10;

    protected override IEnumerator Run()
    {
        var options = new BossOptions {Boss = BossType.Bloonarius, Tiers = 2, SpawnRounds = "40, 42"};
        yield return StartCustomGame(options, Challenge(39).Build());
        var bridge = InGame.instance.bridge;
        var spawner = bridge.Simulation.map.spawner;
        var manager = spawner.bossBloonManager;
        bridge.SetFastForward(true);

        // Round 40 brings tier 1
        Bloon? boss;
        var start = Time.realtimeSinceStartup;
        while ((boss = manager.CurrentBoss) == null)
        {
            if (Time.realtimeSinceStartup - start > StallSeconds) Fail("Tier 1 never came");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            NoAutoPlay();
            RemoveBloons();
            yield return new WaitForSecondsRealtime(0.25f);
        }

        // It is beaten, then hit ten times while it lies dying, by damage that ignores invulnerability: each hit starts
        // its dying over, and without the fix holds its round once more
        Hit(boss, boss.bloonModel.maxHealth * 2f, false);
        var mostHeld = 0;
        for (var hit = 1; hit <= DyingHits && !boss.IsDestroyed; hit++)
        {
            yield return new WaitForSecondsRealtime(0.1f);
            if (boss.IsDestroyed) break;
            Hit(boss, boss.bloonModel.maxHealth * 0.2f, true);
            mostHeld = Mathf.Max(mostHeld, HeldRounds().Values.DefaultIfEmpty(0).Max());
        }
        Assert(!boss.IsDestroyed, $"Tier 1 was gone before {DyingHits} hits: they must land while it lies dying");

        start = Time.realtimeSinceStartup;
        while (!boss.IsDestroyed)
        {
            if (Time.realtimeSinceStartup - start > StallSeconds) Fail($"Tier 1 was never destroyed: {Blocks()}");
            mostHeld = Mathf.Max(mostHeld, HeldRounds().Values.DefaultIfEmpty(0).Max());
            yield return null;
        }
        Log($"tier 1 gone, its round held at most {mostHeld} times: {Blocks()}");
        AssertEquals(mostHeld, 1, "Times the dying boss held its round");
        AssertEquals(HeldRounds().Values.Sum(), 0, "Rounds held once tier 1 is gone");

        // Its round ends, and tier 2 comes on round 42
        start = Time.realtimeSinceStartup;
        while (manager.CurrentBoss == null)
        {
            if (Time.realtimeSinceStartup - start > StallSeconds)
            {
                Fail($"The game stalled after tier 1: round {bridge.GetCurrentRound() + 1}, rounds active " +
                     $"{bridge.AreRoundsActive()}, spawned round {spawner.spawnedRound}, bloons {InGame.instance.GetBloons().Count}, " +
                     $"tiers {CustomBossState.HighestDefeatedTier}, {Blocks()}");
            }
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            NoAutoPlay();
            RemoveBloons();
            yield return new WaitForSecondsRealtime(0.25f);
        }
        AssertEquals(CustomBossState.HighestDefeatedTier, 1, "Defeated tiers when tier 2 comes");
        AssertEquals(TierMath.TierOf(manager.CurrentBoss.bloonModel.id), 2, "Tier of the next boss");
        AssertEquals(bridge.GetCurrentRound() + 1, 42, "Round tier 2 comes on");
        yield return ToMainMenu();
    }

    /// <summary>
    /// A hit with no armour in the way, that also hits an invulnerable boss if <paramref name="ignoreInvulnerable"/>
    /// </summary>
    private static void Hit(Bloon boss, float damage, bool ignoreInvulnerable)
    {
        boss.ClearArmour();
        boss.Damage(damage, null, false, false, false, null, Il2Cpp.BloonProperties.None,
            Il2Cpp.BloonProperties.None, false, false, true, ignoreInvulnerable, new Il2CppSystem.Nullable<int>());
    }

    private static void RemoveBloons()
    {
        foreach (var bloon in InGame.instance.GetBloons().ToArray())
        {
            if (!bloon.bloonModel.isBoss && !bloon.bloonModel.isBossSegment) bloon.Destroy();
        }
    }

    /// <summary>
    /// The rounds whose end the game holds back, with how many times each is held
    /// </summary>
    private static Dictionary<int, int> HeldRounds()
    {
        var held = new Dictionary<int, int>();
        foreach (var pair in InGame.instance.bridge.Simulation.map.spawner.blockRoundEnding) held[pair.Key] = pair.Value;
        return held;
    }

    private static string Blocks() =>
        $"held rounds [{string.Join(", ", HeldRounds().Select(pair => $"{pair.Key + 1}x{pair.Value}"))}]";
}
