using System.Collections;
using CustomBossChallenge.Api.Testing;
using BTD_Mod_Helper.Api;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The test boss plays in a custom game (#375): the first test of a boss mod that is not part of
/// <c>CustomBossChallenge.dll</c>, written on <see cref="BossModTest"/> like the tests of any boss mod. It runs with
/// <c>-q test mod CustomBossChallenge.TestBoss</c> (Run-InGameTests.ps1 does), and writes the receipt
/// <c>TestResults/ingame-testboss.json</c>. The boss is only available while <c>CBC_TESTBOSS</c> is 1.
/// </summary>
public class TestBossGameTest : BossModTest
{
    private const string Switch = "CBC_TESTBOSS";

    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(Switch);
        System.Environment.SetEnvironmentVariable(Switch, "1");
        try
        {
            var boss = ModContent.GetInstance<TestBossDefinition>();
            Assert(boss.IsRegistered, "CBC knows the test boss");
            Assert(boss.IsAvailable, "The test boss is available while the tests switch it on");

            yield return StartBossGame(new BossTestSetup(boss.Boss) {Tiers = 2}, dcm => dcm.startRules.lives = dcm.startRules.maxLives = 1);

            var model = InGame.instance.bridge.Model;
            Assert(model.GetBloon(boss.ModelId(false, 1)) != null, "The game has the boss's model for tier 1");
            Assert(model.GetBloon(boss.ModelId(false, 2)) != null, "The game has the boss's model for tier 2");
            Assert(TestBossDefinition.LastResumed == null, "A new game has nothing to resume");

            // What the boss saves with a round is given back after a retry, from a mod of its own too
            BossDefeatScreen? screen = null;
            yield return LoseAndOpenDefeatScreen(found => screen = found);
            screen!.retryButton.onClick.Invoke();
            yield return WaitFor(() => TestBossDefinition.LastResumed == TestBossDefinition.SavedText, "The saved state coming back", 30);
            yield return ToMainMenu();
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(Switch, before);
        }
    }
}
