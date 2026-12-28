using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// Two mod bosses in one match: what each does to the towers is its own, both can have a panel, and what one has on itself doesn't
/// go over to the other when that one comes
/// </summary>
public class TestBossTwoBossesTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossDefinition.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossDefinition.SwitchVariable, "1");
        try
        {
            yield return Play(ModContent.GetInstance<TestBossDefinition>());
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(TestBossDefinition.SwitchVariable, before);
        }
    }

    private IEnumerator Play(TestBossDefinition other)
    {
        TestBossFull.Forget();
        yield return StartBossGame(new BossTestSetup(Boss.Boss)
        {
            Tiers = 2, SpawnRounds = [100, 101], FirstRound = 39, Lives = 50000, BossHealth = 10, BossSpeed = 0.5f,
            TierBosses = [new BossTestTier(Boss.Boss, false), new BossTestTier(other.Boss, false)]
        }, dcm => dcm.disableMK = true);
        var tower = PlaceTower("DartMonkey", 0, 0);
        yield return SpawnTier(1);
        yield return WaitFrames(200);
        AssertEquals(There.bloonModel.id, Boss.ModelId(false, 1), "The first boss");

        // The one that isn't on the map can do things to the towers, but has nothing of its own to shield
        yield return InHook(other, c =>
        {
            AssertEquals((c.OwnBoss == null, c.Tier), (true, 0), "The other boss isn't there");
            AssertEquals((c.AddShield(100), c.Heal(100), c.SetSpeed(2, 10)), (0f, 0f, false), "and has nothing to shield, heal or hasten");
            Assert(c.Freeze(tower, 60) && c.SlowTower(tower, 0.5f, 60), "It freezes and slows the tower");
            (c.Panel.Text, c.Panel.Visible) = ("other", true);
        });
        yield return InHook(Boss, c =>
        {
            Assert(!c.Freeze(tower, 60), "The tower is frozen already");
            Assert(c.SlowTower(tower, 0.25f, 60), "Slowed more");
            c.AddShield(5000);
            c.SetSpeed(0.5f, 600);
            (c.Panel.Text, c.Panel.Visible) = ("full", true);
        });
        yield return DrawFrames();
        var (first, second) = (AssertNotNull(PanelOnScreen(Boss), "The panel of the first")!, AssertNotNull(PanelOnScreen(other), "The panel of the other")!);
        Assert(System.Math.Abs(first.transform.position.y - second.transform.position.y) > 1, "The panels are under each other");
        // The health bar, and the shield's with it, slides in when a boss comes
        yield return WaitFor(() => ShieldOnScreen > 0.9f, "The bar of the shield", 5);
        yield return PanelTestPictures.Picture("two-bosses");

        // Each takes away only its own
        yield return InHook(other, c => c.ReleaseTowers());
        Assert(tower.IsAttackingDisabled, "Still frozen by the first");
        yield return InHook(Boss, c => c.ReleaseTowers());
        Assert(!tower.IsAttackingDisabled, "Now it is free");

        // The first is beaten, and the other comes as it is
        Hurt(There, 5000);
        yield return BeatBoss();
        AssertEquals(HookCalls(Boss, nameof(Boss.OnTierDefeated)), 1, "It is told");
        yield return new UnityEngine.WaitForSeconds(2);
        yield return PanelTestPictures.Picture("two-between");
        PanelTestPictures.OnTheScreen(PanelOnScreen(other)!, this);
        yield return SpawnTier(2);
        yield return WaitFrames(200);
        AssertEquals(There.bloonModel.id, other.ModelId(false, 2), "The other boss");
        yield return InHook(other, c =>
        {
            AssertEquals((c.Shield, c.SpeedMultiplier, c.Tier), (0f, 1f, 2), "It has no shield and its own speed");
            AssertEquals(c.HighestDefeatedTier, 1, "The tier beaten");
            AssertEquals(c.AddShield(100), 100f, "It can have a shield now");
        });
        yield return InHook(Boss, c => AssertEquals((c.OwnBoss == null, c.Shield), (true, 0f), "The first has none"));
        yield return WaitFor(() => ShieldOnScreen == 1f, "The bar of the other's shield", 5);
        yield return ToMainMenu();
    }
}
