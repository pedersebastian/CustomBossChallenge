using System.Collections;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// What a boss has on itself and on the towers when a round is saved: what lasts for a time is on in the match and not in the
/// save, as nobody would end it there (#477), and a shield without a time comes back with the boss
/// </summary>
public class TestBossEffectsSavedTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return StartWithBoss();
        PlaceTower("DartMonkey", -40, 40);
        yield return WaitFrames(5);
        yield return InHook(c =>
        {
            c.AddShield(500);
            c.MakeInvulnerable(1000);
            c.SetSpeed(0.25f, 1000);
            c.MakeImmune(TowerSet.Magic, 1000);
            var tower = c.AllTowers(false)[0];
            Assert(c.SlowTower(tower, 0.5f, 1000) && c.LockUpgrades(tower, 1000) && c.LockAbilities(tower, 1000), "The tower is held");
        });
        yield return SaveRound();
        yield return InHook(c => AssertEquals((c.Shield, c.MaxShield, c.IsInvulnerable, There.trackSpeedMultiplier), (500f, 500f, true, 0.25f), "On still in the match after the save"));
        yield return InHook(c => AssertEquals((c.ImmuneTo, c.ImmuneSecondsLeft > 500), (TowerSet.Magic, true), "Its immunity goes on after the save"));
        AssertTower(true, "after the save");

        yield return ContinueSavedGame();
        AssertBack(500, "in a continued game");
        yield return InHook(c =>
        {
            AssertEquals((c.Shield, c.MaxShield, c.ShieldSecondsLeft), (500f, 500f, float.PositiveInfinity), "The shield came back");
            AssertEquals(c.AddShield(100), 600f, "and can be added to");
            Assert(c.RemoveShield() && c.Shield == 0, "and removed");
        });

        // One with a time doesn't come back
        yield return StartWithBoss();
        yield return InHook(c => c.AddShield(400, 1000));
        yield return SaveRound();
        yield return InHook(c =>
        {
            AssertEquals((c.Shield, c.MaxShield), (400f, 400f), "On still in the match after the save");
            AssertNear(c.ShieldSecondsLeft, 1000, 200, "Its time goes on");
        });
        yield return ContinueSavedGame();
        AssertBack(0, "in a continued game, the timed shield");
        yield return ToMainMenu();
    }

    private void AssertBack(float shield, string when)
    {
        Assert(!There.IsInvulnerable, $"The boss can be hurt {when}");
        AssertEquals(There.TowerSetImmunity, TowerSet.None, $"Every class hurts the boss {when}");
        AssertEquals(There.trackSpeedMultiplier, 1f, $"The boss has its own speed {when}");
        AssertEquals(There.HasArmour ? There.CurrentArmourAmount : 0, (int) shield, $"The boss's shield {when}");
        if (TowersOnMap.Count > 0) AssertTower(false, when);
    }

    private void AssertTower(bool held, string when)
    {
        var tower = TowersOnMap.First();
        var own = InGame.instance.bridge.Model.GetTowerFromId("DartMonkey");
        AssertEquals((tower.IsNotUpgradeable, tower.AreAbilitiesDisabled), (held, held), $"The tower's locks {when}");
        AssertNear(TestBossTowersTest.RateOf(tower), TestBossTowersTest.RateOf(own) * (held ? 2 : 1), 0.001f, $"The time between the tower's shots {when}");
    }

    /// <summary>The boss is on the map from the start, so the first round that is saved has it</summary>
    private IEnumerator StartWithBoss()
    {
        yield return ToMainMenu();
        TestBossFull.Forget();
        yield return StartBossGame(new BossTestSetup(Boss.Boss)
            {Tiers = 1, SpawnRounds = [45], FirstRound = 10, Lives = 50000, BossHealth = 10, BossSpeed = 0.2f}, dcm => dcm.disableMK = true);
        yield return SpawnTier(1);
        yield return WaitFrames(200);
    }
}
