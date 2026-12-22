using System.Collections;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A boss can end its Freeze and LockSelling early, from each of the contexts that can (#512): the game's own tower is free
/// in the same frame, and one that another boss holds too is not
/// </summary>
public class TowerEffectsEndTest : ContinueTestBase
{
    private const float Endless = float.PositiveInfinity;

    protected override IEnumerator Run()
    {
        yield return StartCustomGame(new BossOptions {Tiers = 1, SpawnRounds = "45"}, Challenge(39, 0.1f).Build());
        CreateTowerAt(InGame.instance.bridge, new Vector2(-40, 40), Game.instance.model.GetTowerFromId("DartMonkey"));
        CreateTowerAt(InGame.instance.bridge, new Vector2(40, 40), Game.instance.model.GetTowerFromId("DartMonkey"));
        yield return WaitFor(() => InGame.instance.GetTowers().Count >= 2, "Both towers");

        // All in one frame from here
        var towers = InGame.instance.GetTowers().ToArray();
        var (first, second) = (towers[0], towers[1]);
        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        var tick = new BossTickContext {Boss = BossType.Bloonarius, Manager = manager};
        var skull = new BossSkullContext {Boss = BossType.Bloonarius, Manager = manager};
        var tier = new BossTierContext {Boss = BossType.Bloonarius, Manager = manager};
        var other = new BossTickContext {Boss = BossType.Lych, Manager = manager};

        foreach (var (hook, unfreeze, unlock) in new (string, System.Func<Tower, bool>, System.Func<Tower, bool>)[]
                 {
                     ("OnTick", tick.Unfreeze, tick.UnlockSelling), ("OnSkull", skull.Unfreeze, skull.UnlockSelling),
                     ("OnTierDefeated", tier.Unfreeze, tier.UnlockSelling)
                 })
        {
            Assert(!unfreeze(first) && !unlock(first), $"{hook}: there is nothing to end on a free tower");
            Assert(tick.Freeze(first, Endless) && tick.LockSelling(first, Endless), $"{hook}: the tower is held");
            AssertHeld(first, true, true, hook);
            Assert(unfreeze(first), $"{hook}: the freeze ended");
            AssertHeld(first, false, true, $"{hook}, unfrozen");
            Assert(unlock(first), $"{hook}: the lock ended");
            AssertHeld(first, false, false, $"{hook}, unlocked");
        }

        // One that another boss holds too stays until that one lets go
        tick.Freeze(first, Endless);
        other.Freeze(first, Endless);
        Assert(!tick.Unfreeze(first), "Another boss holds it still");
        AssertHeld(first, true, false, "held by the other boss");
        Assert(other.Unfreeze(first), "The last one let go");
        AssertHeld(first, false, false, "held by none");

        // Everything at once, but the other boss's
        tick.Freeze(first, Endless);
        tick.LockSelling(first, Endless);
        tick.Freeze(second, Endless);
        other.LockSelling(second, Endless);
        tier.ReleaseTowers();
        AssertHeld(first, false, false, "after ReleaseTowers");
        AssertHeld(second, false, true, "after ReleaseTowers, locked by the other boss");
        other.ReleaseTowers();
        AssertHeld(second, false, false, "after the other boss's ReleaseTowers");

        // It can be held again, and what was ended is not put back later
        Assert(tick.Freeze(first, Endless), "Frozen again");
        yield return new WaitForSecondsRealtime(0.5f);
        AssertHeld(first, true, false, "frozen again");
        AssertHeld(second, false, false, "a moment later");
        yield return ToMainMenu();
    }

    private void AssertHeld(Tower tower, bool frozen, bool locked, string when)
    {
        AssertEquals(tower.IsAttackingDisabled, frozen, $"The game's tower can't attack ({when})");
        AssertEquals(tower.IsSellingBlocked, locked, $"The game's tower can't be sold ({when})");
        AssertEquals(BossTowerEffects.IsOn(tower, BossTowerEffects.Freeze), frozen, $"Frozen for CBC ({when})");
        AssertEquals(BossTowerEffects.IsOn(tower, BossTowerEffects.LockSelling), locked, $"Locked for CBC ({when})");
    }
}
