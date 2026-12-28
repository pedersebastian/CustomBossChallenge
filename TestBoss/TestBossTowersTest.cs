using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>What a boss does to towers, its own bloons and the player's cash from a hook</summary>
public class TestBossTowersTest : ToolkitTestBase
{
    internal static float RateOf(Tower tower) => RateOf(tower.towerModel);

    internal static float RateOf(Il2CppAssets.Scripts.Models.Towers.TowerModel tower) => tower.GetWeapons()[0].Rate;

    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch();
        var bridge = InGame.instance.bridge;
        CreateTowerAt(bridge, new Vector2(-40, 40), Game.instance.model.GetTowerFromId("DartMonkey"), costOverride: 0);
        yield return WaitFor(() => InGame.instance.GetTowers().Count > 0, "The tower");
        yield return WaitFrames(5);
        var tower = TowersOnMap.First();
        var rate = RateOf(tower);

        yield return InHook(c =>
        {
            AssertEquals(c.AllTowers(false).Count, 1, "Every tower");
            Assert(c.LockUpgrades(tower, 1) && tower.IsNotUpgradeable, "It can't be upgraded");
            Assert(c.LockAbilities(tower, 1) && tower.AreAbilitiesDisabled, "Its abilities can't be used");
            Assert(c.Freeze(tower, 1), "It is frozen");
            AssertNear(c.FreezeSecondsLeft(tower), 1, 0.05f, "For a second");
            Assert(c.SlowTower(tower, 0.5f, 1), "It is slowed");
            AssertNear(RateOf(tower), rate * 2, 0.001f, "The time between its shots");
        });
        yield return WaitFrames(70);
        yield return InHook(c =>
        {
            Assert(!tower.IsNotUpgradeable && !tower.AreAbilitiesDisabled && !tower.IsAttackingDisabled, "Everything is over after a second");
            AssertNear(RateOf(tower), rate, 0.001f, "The time between its shots, after");
            AssertEquals(c.FreezeSecondsLeft(tower), 0f, "No freeze left");

            // Again and stronger, ended one at a time, and all at once
            c.SlowTower(tower, 0.5f, 60);
            c.SlowTower(tower, 0.25f, 60);
            AssertNear(RateOf(tower), rate * 4, 0.001f, "The last slow counts, not both");
            Assert(c.UnslowTower(tower) && !c.UnslowTower(tower), "The slow is ended, once");
            AssertNear(RateOf(tower), rate, 0.001f, "The time between its shots, ended");
            c.LockUpgrades(tower, 60);
            Assert(c.UnlockUpgrades(tower) && !tower.IsNotUpgradeable, "Upgrades again");
            c.LockAbilities(tower, 60);
            Assert(c.UnlockAbilities(tower) && !tower.AreAbilitiesDisabled, "Abilities again");
            c.Freeze(tower, float.PositiveInfinity);
            AssertEquals(c.FreezeSecondsLeft(tower), float.PositiveInfinity, "Frozen for good");
            c.LockUpgrades(tower, 60);
            c.SlowTower(tower, 0.5f, 60);
            c.ReleaseTowers();
            Assert(!tower.IsNotUpgradeable && !tower.IsAttackingDisabled, "ReleaseTowers ends the locks");
            AssertNear(RateOf(tower), rate, 0.001f, "and the slow");
        });

        // A tower that is sold while it is held is no trouble
        yield return InHook(c =>
        {
            c.SlowTower(tower, 0.5f, 0.2f);
            c.LockUpgrades(tower, 0.2f);
        });
        tower.Destroy();
        yield return WaitFrames(30);
        yield return InHook(c => AssertEquals(c.AllTowers(true).Count, 0, "No towers"));

        // Cash: exactly as much as said, and no more than there is
        yield return InHook(c =>
        {
            var cash = c.Cash;
            Assert(cash > 200, $"Cash to take: {cash}");
            AssertEquals(c.TakeCash(100.7), 100.0, "Whole dollars are taken");
            AssertNear((float) c.Cash, (float) cash - 100, 0.01f, "The cash");
            AssertEquals(c.GiveCash(100), 100.0, "Given back");
            AssertNear((float) c.Cash, (float) cash, 0.01f, "The cash is what it was");
            AssertEquals(c.TakeCash(1e12), System.Math.Floor(cash), "All there is");
            AssertEquals((c.TakeCash(50), c.TakeCash(-5), c.GiveCash(-5), c.GiveCash(double.NaN)), (0.0, 0.0, 0.0, 0.0), "Nothing");
            c.GiveCash(cash);
            AssertEquals(c.Lives, InGame.instance.GetHealth(), "The lives");
            var lives = c.Lives;
            AssertEquals((c.TakeLives(10.5), c.TakeLives(0.5), c.TakeLives(-5), c.TakeLives(double.NaN)), (10.0, 0.0, 0.0, 0.0), "Whole lives");
            AssertEquals(c.Lives, lives - 10, "The lives after");
        });

        // A tower the boss eats, with some of its worth back
        var eaten = PlaceTower("DartMonkey-020", 0, 0);
        yield return WaitFrames(5);
        yield return InHook(c =>
        {
            eaten.worth = 1000;
            c.SlowTower(eaten, 0.5f, 60);
            var cash = c.Cash;
            Assert(c.DestroyTower(eaten, 0.5f) && !c.DestroyTower(eaten), "It is taken once");
            AssertNear((float) (c.Cash - cash), 500, 0.5f, "Half of its worth");
        });
        yield return WaitFrames(5);
        AssertEquals(TowersOnMap.Count, 0, "It is gone");

        // Its own bloons: a popped one is told, a leaked one isn't a pop
        foreach (var bloon in InGame.instance.GetBloons().Where(b => b.bloonModel.id == TestBossFull.Minion)) bloon.Destroy();
        yield return WaitFrames(5);
        var (popped, leaked) = (TestBossFull.Popped, TestBossFull.Leaks);
        Bloon[] minions = [];
        yield return InHook(c =>
        {
            AssertEquals(c.OwnedBloons().Count, 0, "None of its own");
            c.Dash(200);
            AssertEquals(c.SpawnOwned(TestBossFull.Minion, 3, 10, -40), 3, "Three of its own");
        });
        yield return InHook(c =>
        {
            minions = c.OwnedBloons(TestBossFull.Minion).ToArray();
            AssertEquals((minions.Length, c.OwnedBloons().Count, c.OwnedBloons("Red").Count), (3, 3, 0), "Its own on the map");
            Assert(c.BloonsNear(minions[0], 5).Any(b => b.Pointer == minions[0].Pointer), "One is near itself");
            Assert(c.BloonsNear(c.OwnBoss!, 5000).All(b => !b.bloonModel.isBoss), "The boss isn't among the bloons near");
        });
        Hurt(minions[0], 100000);
        yield return WaitFrames(5);
        AssertEquals((TestBossFull.Popped, TestBossFull.Leaks), (popped + 1, leaked), "One popped, none leaked");
        yield return WaitFor(() => TestBossFull.Leaks == leaked + 2, "The other two leaking", 60);
        yield return WaitFrames(5);
        AssertEquals(TestBossFull.Popped, popped + 1, "Leaking isn't popping");

        // Another is made to stand still, and then to run
        Bloon one = null!;
        yield return InHook(c =>
        {
            c.ResetSpeed();
            c.SpawnOwned(TestBossFull.Minion, 1, 10, -150);
        });
        yield return InHook(c => one = c.OwnedBloons(TestBossFull.Minion).Last());
        var still = one.DistanceTraveled;
        yield return InHook(c => Assert(c.SetBloonSpeed(one, 0, 1) && !c.SetBloonSpeed(one, 2, 0), "Its speed is changed"));
        still = one.DistanceTraveled;
        yield return WaitFrames(50);
        AssertNear(one.DistanceTraveled, still, 0.01f, "It stands still");
        yield return WaitFrames(20);
        var (from, frame) = (one.DistanceTraveled, MatchFrame);
        Assert(from > still, "It goes on when the time is up");
        yield return WaitFrames(30);
        var plain = (one.DistanceTraveled - from) / (MatchFrame - frame);
        yield return InHook(c => c.SetBloonSpeed(one, 2, 100));
        (from, frame) = (one.DistanceTraveled, MatchFrame);
        yield return WaitFrames(30);
        AssertNear((one.DistanceTraveled - from) / (MatchFrame - frame) / plain, 2, 0.05f, "Twice as fast");
        yield return ToMainMenu();
    }
}
