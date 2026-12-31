using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// A match that ends while the boss has towers slowed logs no error, with Retry Last Round or back to the main menu. CBC hears
/// of the end when the game has taken the match apart, and taking the slow off a tower there threw inside the game, once for
/// each tower.
/// </summary>
public class TestBossSlowedAtEndTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        var errors = new List<string>();
        void Logged(string section, string message) => errors.Add($"{section}: {string.Join(" ", message.Split('\n').Take(2))}");
        MelonLoader.MelonLogger.ErrorCallbackHandler += Logged;
        try
        {
            // The boss is on the map from the start, so the first round that is saved has it
            yield return StartBossGame(new BossTestSetup(Boss.Boss)
                {Tiers = 1, SpawnRounds = [45], FirstRound = 10, Lives = 50000, BossHealth = 10, BossSpeed = 0.2f}, dcm => dcm.disableMK = true);
            yield return SpawnTier(1);
            yield return WaitFrames(200);
            PlaceTower("DartMonkey", -40, 40);
            PlaceTower("DartMonkey", -40, 70);
            yield return WaitFrames(5);
            yield return SaveRound();

            yield return HoldTowers();
            yield return RetryLastRound();
            AssertEquals(string.Join(" | ", errors), "", "Errors logged after a retry with slowed towers");
            CheckRates(1, "after the retry");

            yield return HoldTowers();
            yield return ToMainMenu();
            AssertEquals(string.Join(" | ", errors), "", "Errors logged after leaving a match with slowed towers");
        }
        finally
        {
            MelonLoader.MelonLogger.ErrorCallbackHandler -= Logged;
        }
    }

    private IEnumerator HoldTowers()
    {
        yield return InHook(c =>
        {
            foreach (var tower in c.AllTowers(false))
            {
                Assert(c.SlowTower(tower, 0.5f, 1000) && c.Freeze(tower, 1000) && c.LockUpgrades(tower, 1000), "The tower is held");
            }
        });
        CheckRates(2, "while they are slowed");
    }

    private void CheckRates(float times, string when)
    {
        var own = TestBossTowersTest.RateOf(InGame.instance.bridge.Model.GetTowerFromId("DartMonkey"));
        AssertEquals(TowersOnMap.Count, 2, $"The towers on the map {when}");
        foreach (var tower in TowersOnMap) AssertNear(TestBossTowersTest.RateOf(tower), own * times, 0.001f, $"The time between a tower's shots {when}");
    }
}
