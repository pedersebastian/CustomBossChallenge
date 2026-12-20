using System;
using System.Collections;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// Tiers 6 to 10 of a mod boss (#467): the boss's own health and speed for them where it gives tables, CBC's rule of
/// 1.5 times for each tier where it doesn't (its Elite here), and the boss's <c>ChangeExtraTier</c> called once for each
/// extra tier with the numbers of the tier, not twice and not for tiers 1 to 5.
/// </summary>
public class TestBossExtraTiersTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        try
        {
            var boss = ModContent.GetInstance<TestBossFull>();
            Assert(boss.IsRegistered, "CBC knows the boss");

            foreach (var elite in new[] {false, true})
            {
                TestBossFull.Forget();
                var setup = new BossTestSetup(boss.Boss) {Tiers = 9, Elite = elite, Lives = 5000};
                yield return StartBossGame(setup);
                var game = InGame.instance.GetGameModel();
                var tier5 = game.GetBloon(BossOptions.BossIdOf(boss.Boss, elite, 5));

                for (var tier = 6; tier <= 9; tier++)
                {
                    var id = BossOptions.BossIdOf(boss.Boss, elite, tier);
                    Assert(game.DoesBloonExist(id), $"{id} is in the match");
                    var model = game.GetBloon(id);
                    var step = tier - 5;
                    var health = elite ? tier5.maxHealth * TierMath.ExtraTierFactor(tier) : boss.ExtraTierHealth![step - 1];
                    Assert(Math.Abs(model.maxHealth - health) <= 2, $"{id} health {model.maxHealth}, expected {health}");
                    // No table for the Elite speed: tier 5's is kept; the normal boss has its own
                    var speed = elite ? tier5.speed : boss.ExtraTierSpeed![step - 1];
                    Assert(Math.Abs(model.speed - speed) < 0.001, $"{id} speed {model.speed}, expected {speed}");
                    AssertEquals(model.leakDamage, (float) (TestBossFull.ExtraTierLeakDamage + step), $"{id} was changed by the boss's hook (leak damage {model.leakDamage}, hook calls {TestBossFull.ExtraTiersChanged.Count})");
                    // The game's own abilities are amplified, as for the game's bosses
                    Assert(model.maxHealth > tier5.maxHealth, $"{id} has more health than tier 5");
                }

                AssertEquals(TestBossFull.ExtraTiersChanged.Count, 4, "The hook is called once for each extra tier");
                for (var tier = 6; tier <= 9; tier++)
                {
                    Assert(TestBossFull.ExtraTiersChanged.Contains((tier, elite)), $"The hook was asked about tier {tier}");
                }

                // The tier 5 model is shared and left as it was
                Assert(tier5.leakDamage != TestBossFull.ExtraTierLeakDamage + 1, "Tier 5 wasn't changed by the extra-tier hook");
                yield return ToMainMenu();
            }
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
            TestBossFull.Forget();
        }
    }
}
