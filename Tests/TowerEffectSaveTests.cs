using System.Collections;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A boss's Freeze and LockSelling are only the game's own flags on the tower, which the round's save carries like any
/// other: a tower frozen when a round ended must not come back frozen and unsellable from Retry Last Round or Continue,
/// where CBC no longer knows about the effect (#477). The match goes on frozen as before, the save is made without them.
/// </summary>
[FullSuiteOnly("plays rounds with towers frozen and locked, then retries and continues")]
public class TowerEffectSaveTest : ContinueTestBase
{
    private const int Forever = 1_000_000;

    private static Tower WeakTower() => InGame.instance.GetTowers().ToArray()
        .Where(tower => tower.towerModel.baseId == "DartMonkey")
        .OrderBy(tower => (tower.Position.X + 40) * (tower.Position.X + 40) + (tower.Position.Y - 40) * (tower.Position.Y - 40))
        .First();

    private void Affect(Tower tower)
    {
        var until = (long) InGame.instance.bridge.Simulation.time.elapsed + Forever;
        Assert(BossTowerEffects.Apply(tower, BossTowerEffects.Freeze, until), "The freeze is on");
        Assert(BossTowerEffects.Apply(tower, BossTowerEffects.LockSelling, until), "The lock is on");
        Assert(tower.IsAttackingDisabled && tower.IsSellingBlocked, "The game's tower shows the freeze and the lock");
    }

    private void AssertFree(string when)
    {
        foreach (var tower in InGame.instance.GetTowers().ToArray())
        {
            Assert(!tower.IsAttackingDisabled, $"A {tower.towerModel.baseId} is frozen {when}");
            Assert(!tower.IsSellingBlocked, $"A {tower.towerModel.baseId} can't be sold {when}");
        }
    }

    protected override IEnumerator Run()
    {
        // Round 39 has no boss. A strong tower plays it, and a weak one is frozen and locked through it
        var options = new BossOptions {Tiers = 1, SpawnRounds = "45"};
        yield return StartCustomGame(options, Challenge(39, 0.1f).Build());
        var bridge = InGame.instance.bridge;
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        CreateTowerAt(bridge, new Vector2(-40, 40), Game.instance.model.GetTowerFromId("DartMonkey"));
        yield return WaitFor(() => InGame.instance.GetTowers().Count >= 2, "Both towers", 20);
        var weak = WeakTower();
        Affect(weak);

        yield return PlayRound();
        Assert(CustomBossRetries.HasLastRound(40), "No snapshot of round 40");
        // The save was made without the effects, the match still has them
        Assert(weak.IsAttackingDisabled && weak.IsSellingBlocked, "The effects are still on in the match after the round's save");
        Assert(BossTowerEffects.IsOn(weak, BossTowerEffects.Freeze) && BossTowerEffects.IsOn(weak, BossTowerEffects.LockSelling),
            "CBC still knows the effects after the round's save");

        CustomBossRetries.RetryFrom(40, true);
        yield return WaitForLoadedGame();
        yield return new WaitForSecondsRealtime(2);
        AssertFree("after Retry Last Round");

        // The same for a game that was closed: the saved game on disk is from the same save
        var again = WeakTower();
        Affect(again);
        yield return PlayRound();
        yield return CloseGame();
        ClickBossCreator();
        Popup? popup = null;
        yield return WaitForPopup(found => popup = found);
        yield return ClosePopup(popup!, true);
        yield return WaitForLoadedGame();
        yield return new WaitForSecondsRealtime(2);
        AssertFree("after Continue");

        // What a boss does again after the reload works as before
        var third = WeakTower();
        Affect(third);
        BossTowerEffects.ReleaseAll();
        AssertFree("after the match's effects are put back");

        // Endless seconds last: a freeze that was over three frames later is #478
        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        Assert(BossTowerEffects.Apply(manager, third, BossTowerEffects.Freeze, float.PositiveInfinity), "A freeze of endless seconds is on");
        yield return new WaitForSecondsRealtime(3);
        Assert(third.IsAttackingDisabled && BossTowerEffects.IsOn(third, BossTowerEffects.Freeze), "A freeze of endless seconds is over after 3 seconds");
        BossTowerEffects.ReleaseAll();
        AssertFree("after the match's effects are put back");
        yield return ToMainMenu();
    }
}
