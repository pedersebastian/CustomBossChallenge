using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2Cpp;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// What <see cref="BossModels"/> gives a boss of its own from the game's (#576), in a match: each ability at all four skulls of a boss
/// whose lender has three, what a lead, purple and camo boss is hurt by, and that it is all there after a retry and in a continued game
/// </summary>
public class TestBossLentAbilitiesTest : ToolkitTestBase
{
    private const float Share = 0.1f;

    protected override IEnumerator RunWithBoss()
    {
        foreach (var ability in new[] {HostAbility.VortexStun, HostAbility.PhayzeShield, HostAbility.DreadbloonArmour})
        {
            yield return StartMatch(beforeStart: () => TestBossFull.ChangeModel = c =>
            {
                var model = c.GameModel.GetBloon("TestBossFull1");
                BossModels.RemoveHostAbilities(model);
                // Before the skulls for one of them and after for the others: both orders keep both
                if (ability == HostAbility.PhayzeShield) BossModels.SetSkulls(model, c.GameModel, [0.8f, 0.6f, 0.4f, 0.2f], 1);
                var lent = BossModels.LendAbility(model, c.GameModel, ability, 1, healthShare: Share);
                if (ability != HostAbility.PhayzeShield) BossModels.SetSkulls(model, c.GameModel, [0.8f, 0.6f, 0.4f, 0.2f], 1);
                Assert(lent && !BossModels.LendAbility(model, c.GameModel, ability, 1), $"{ability} is lent, once");
            });
            AssertEquals(ModCustomBoss.SkullsOf(There.bloonModel)!.Length, 4, "Its own skulls and no others");
            var game = InGame.instance.bridge.Model;
            var without = BossModels.Copy(game, "TestBossFull1", "TestBossFullWithout");
            BossModels.RemoveHostAbilities(without);
            AssertEquals(ModCustomBoss.SkullsOf(without)?.Length ?? 0, 0, "Nothing of the host's, its skulls too");
            Assert(BossModels.LendAbility(without, game, ability, 1), "A boss without skulls can have it");
            AssertEquals(string.Join(" ", ModCustomBoss.SkullsOf(without)!.Select(share => share.ToString(System.Globalization.CultureInfo.InvariantCulture))), "0.75 0.5 0.25", "And gets the owner's skulls");
            var tower = PlaceTower("DartMonkey", There.Position.X + 20, There.Position.Y + 25);
            yield return InHook(c =>
            {
                c.SetSpeed(0, float.PositiveInfinity);
            });
            var tenth = There.bloonModel.maxHealth * Share;
            Log($"{ability} at arrival: armour {There.CurrentArmourAmount} of {tenth}, immune to {There.TowerSetImmunity}");
            if (ability == HostAbility.PhayzeShield)
            {
                yield return WaitFor(() => !There.IsInvulnerable, "The boss can be hurt", 20);
                foreach (var id in new[] {"DartMonkey-030"})
                {
                    var (shield, health) = (There.CurrentArmourAmount, There.health);
                    var two = new[] {(-22, 24), (22, 24)}.Select(at => PlaceTower(id, There.Position.X + at.Item1, There.Position.Y + at.Item2)).ToList();
                    yield return WaitFrames(300);
                    foreach (var one in two) yield return SellTower(one);
                    Log($"{id} on the shield: {shield} to {There.CurrentArmourAmount}, health {health} to {There.health}");
                    AssertEquals((There.CurrentArmourAmount < shield, There.health), (true, health), $"{id} breaks the shield, and not the health under it");
                }
            }

            for (var skull = 1; skull <= 4; skull++)
            {
                if (There.HasArmour)
                {
                    yield return WaitFor(() => !There.IsInvulnerable, "The boss can be hurt", 20);
                    Hurt(There, There.CurrentArmourAmount);
                    yield return WaitFrames(10);
                    Log($"{ability}: the armour is broken ({There.CurrentArmourAmount} left), immune to {There.TowerSetImmunity}");
                }

                yield return GoToSkull(skull);
                var stunned = false;
                var armour = 0f;
                for (var i = 0; i < 20; i++)
                {
                    stunned |= IsStunned(tower);
                    armour = Mathf.Max(armour, There.CurrentArmourAmount);
                    yield return WaitFrames(3);
                }

                Log($"{ability} at skull {skull}: stunned {stunned}, armour {armour}, immune to {There.TowerSetImmunity}");
                AssertEquals(stunned, ability == HostAbility.VortexStun, $"The tower is stunned at skull {skull}");
                if (ability == HostAbility.VortexStun) AssertEquals(armour, 0f, "No armour with a stun");
                else AssertNear(armour, tenth, tenth * 0.02f, $"A tenth of its health at skull {skull}");
                AssertEquals(There.TowerSetImmunity != TowerSet.None, ability == HostAbility.DreadbloonArmour, $"The armour's immunity at skull {skull}");
            }

            // The boss's own takes the place of the armour's, which comes back
            if (ability == HostAbility.DreadbloonArmour)
            {
                var armours = There.TowerSetImmunity;
                var other = armours == TowerSet.Magic ? TowerSet.Primary : TowerSet.Magic;
                yield return InHook(c => c.MakeImmune(other, 0.5f));
                yield return InHook(c => AssertEquals(c.ImmuneTo, other, "The boss's"));
                yield return WaitFrames(40);
                yield return InHook(c => AssertEquals(c.ImmuneTo, armours, "The armour's when the boss's is over"));
            }

            yield return BeatBoss(90);
            yield return ToMainMenu();
        }
    }

    private static bool IsStunned(Il2CppAssets.Scripts.Simulation.Towers.Tower tower) =>
        tower.mutators != null && tower.mutators.ToArray().Any(mutator => mutator.mutator?.id == "TowerStun");
}

/// <summary>A lead, a purple and a camo boss (#576), by what real towers do to it, also in a continued game</summary>
public class TestBossPropertiesTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        foreach (var (properties, camo, harmless, hurts) in new[]
                 {
                     (BloonProperties.Lead, false, "DartMonkey", "BombShooter-200"),
                     (BloonProperties.Purple, false, "WizardMonkey", "DartMonkey"),
                     (BloonProperties.None, true, "DartMonkey", "NinjaMonkey-200")
                 })
        {
            var name = camo ? "camo" : properties.ToString();
            yield return StartMatch(1000, () => TestBossFull.ChangeModel = c =>
                BossModels.SetProperties(c.GameModel.GetBloon("TestBossFull1"), properties, camo));
            yield return InHook(c => c.SetSpeed(0, float.PositiveInfinity));
            yield return Shoot($"{name} {harmless}", harmless, lost => AssertEquals(lost, 0L, $"{harmless} on a {name} boss"));
            yield return Shoot($"{name} {hurts}", hurts, lost => Assert(lost > 0, $"{hurts} hurts a {name} boss: {lost}"));
            yield return ToMainMenu();
        }
    }

    private IEnumerator Shoot(string what, string id, System.Action<long> lost)
    {
        ClearBloons();
        var before = (long) There.health;
        var towers = new[] {(-22, 24), (22, 24)}.Select(at => PlaceTower(id, There.Position.X + at.Item1, There.Position.Y + at.Item2)).ToList();
        yield return WaitFrames(300);
        foreach (var tower in towers) yield return SellTower(tower);
        yield return WaitFrames(30);
        Log($"{what}: {before - There.health}");
        lost(before - There.health);
    }
}

/// <summary>
/// A small copy of a boss that the boss sends in (#576): it uses its own ability, popping it is not beating a tier, the boss keeps the
/// health bar, and the tier is beaten while another one lives, but the match is won first when that is gone
/// </summary>
public class TestBossCalledBossTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch(beforeStart: () =>
        {
            TestBossFull.CallsBoss = true;
            TestBossFull.ChangeModel = c =>
            {
                ModCustomBoss.AddModel(c.GameModel, BossModels.CopyBoss(c.GameModel, "Vortex1", TestBossFull.Called, 500));
            };
        });
        yield return InHook(c => c.SetSpeed(0, float.PositiveInfinity));
        ClearBloons();
        yield return InHook(c =>
        {
            c.Dash(100);
            AssertEquals(c.SpawnOwned(TestBossFull.Called, 2, 30, -60), 2, "Two are called");
        });
        yield return WaitFrames(30);
        yield return DrawFrames(30);
        var called = BloonsOnMap(TestBossFull.Called);
        AssertEquals(called.Count, 2, "They are on the map");
        foreach (var one in called)
        {
            var node = one.GetUnityDisplayNode();
            Log($"called: {one.health}/{one.bloonModel.maxHealth} at {one.DistanceTraveled}, scale {(node == null ? "none" : node.transform.localScale.ToString())}, leaks {one.bloonModel.leakDamage}");
        }

        foreach (var one in called) AssertSize(one, "when it is called");
        yield return Screenshot("called-boss");
        var boss = There;
        AssertEquals(boss.bloonModel.id, "TestBossFull1", "The boss of the match is the one that called");
        // As any boss of the game, it can't be hurt for a moment when it comes in
        yield return WaitFor(() => !called[0].IsInvulnerable, "The called one can be hurt", 20);
        var tower = PlaceTower("DartMonkey", called[0].Position.X + 15, called[0].Position.Y + 20);
        Hurt(called[0], 200);
        var stunned = false;
        for (var i = 0; i < 20; i++)
        {
            stunned |= tower.mutators != null && tower.mutators.ToArray().Any(mutator => mutator.mutator?.id == "TowerStun");
            yield return WaitFrames(3);
        }

        Log($"stunned by the called one: {stunned}");
        Assert(stunned, "It stuns as Vortex does");

        // Popping one is not beating a tier
        var popped = TestBossFull.Popped;
        for (var i = 0; i < 60 && !called[0].IsDestroyed; i++)
        {
            Hurt(called[0], 500);
            yield return WaitFrames(20);
        }

        yield return WaitFrames(120);
        Assert(called[0].IsDestroyed, "The first is popped");
        AssertEquals(TestBossFull.Popped - popped, 1, "And the boss is told");
        AssertEquals((CustomBossState.HighestDefeatedTier, There.Pointer == boss.Pointer, boss.IsDestroyed), (0, true, false), "No tier is beaten, and the boss is the same");
        AssertEquals(string.Join(" ", TestBossFull.Events), "start spawn1", "No hook of a tier was called");

        // A bloon that comes after it isn't small too
        yield return InHook(c => c.SpawnOwned(TestBossFull.Minion, 3, 10));
        yield return WaitFrames(5);
        foreach (var other in BloonsOnMap(TestBossFull.Minion)) AssertEquals(other.baseScale, 1f, "The size of a minion");

        // One that leaks costs lives, and doesn't end the game as a boss does
        ClearBloons();
        TestBossFull.LetsLeaksCost = true;
        var lives = InGame.instance.GetHealth();
        var leaks = TestBossFull.Leaks;
        yield return InHook(c => AssertEquals(c.SpawnOwned(TestBossFull.Called, 1, 0, 100000), 1, "One at the track's end"));
        yield return WaitFor(() => TestBossFull.Leaks > leaks, "It leaks", 60);
        yield return WaitFrames(30);
        Log($"the leak cost {lives - InGame.instance.GetHealth()} of {lives} lives");
        AssertEquals(lives - InGame.instance.GetHealth(), 100d, "The lives a leak costs");
        Assert(!InGame.instance.bridge.Simulation.GameOver && !boss.IsDestroyed, "The match goes on");

        // A continued game makes the models anew: it can be called there, as small
        yield return SaveRound();
        yield return ContinueSavedGame();
        yield return InHook(c =>
        {
            AssertEquals(There.bloonModel.id, "TestBossFull1", "The boss is back");
            c.SetSpeed(0, float.PositiveInfinity);
            AssertEquals(c.SpawnOwned(TestBossFull.Called, 1, 0, -60), 1, "Called in a continued game");
        });
        yield return WaitFrames(30);
        yield return DrawFrames(30);
        AssertSize(BloonsOnMap(TestBossFull.Called)[0], "in a continued game");

        // The tier is beaten while it lives
        yield return BeatBoss();
        yield return WaitFor(() => CustomBossState.HighestDefeatedTier == 1, "The tier beaten", 20);
        AssertEquals(BloonsOnMap(TestBossFull.Called).Count, 1, "It is there still");
        // The round isn't over before it is gone, and so the match isn't either
        for (var i = 0; i < 40; i++)
        {
            foreach (var other in BloonsOnMap().Where(other => other.bloonModel.id != TestBossFull.Called)) other.Destroy();
            yield return WaitFrames(10);
        }

        AssertEquals((InGame.instance.bridge.Simulation.gameWon, BloonsOnMap(TestBossFull.Called).Count), (false, 1), "Not won while it lives");
        BloonsOnMap(TestBossFull.Called)[0].Destroy();
        yield return WaitFor(() => InGame.instance.bridge.Simulation.gameWon, "The match won when it is gone", 30);
        yield return ToMainMenu();
    }

    /// <summary>Half as big as the game has it, also as it is drawn</summary>
    private void AssertSize(Il2CppAssets.Scripts.Simulation.Bloons.Bloon one, string when)
    {
        AssertNear(one.baseScale, 0.5f, 0.001f, $"Its size {when}");
        if (one.GetUnityDisplayNode() is { } node) AssertNear(node.transform.localScale.x, 0.5f, 0.02f, $"The size it is drawn with {when}");
    }
}

/// <summary>A copy of each of the game's bosses (#576) comes in, goes past its skulls and is popped like a bloon, with the boss untouched</summary>
public class TestBossCallsEachBossTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch(beforeStart: () =>
        {
            TestBossFull.CallsBoss = true;
            TestBossFull.ChangeModel = c =>
            {
                foreach (var boss in TestBossFull.CalledOnes)
                {
                    ModCustomBoss.AddModel(c.GameModel, BossModels.CopyBoss(c.GameModel, boss + "1", TestBossFull.CalledOf(boss), 500));
                }
            };
        });
        yield return InHook(c =>
        {
            c.SetSpeed(0, float.PositiveInfinity);
            c.Dash(100);
        });
        foreach (var (from, id) in new[] {("Diamondback1", "TestBossFullNot"), ("Vortex1", "TestBossFull9"), ("Moab", "TestBossFullNot"), ("NoSuchBoss1", "TestBossFullNot")})
        {
            var refused = false;
            try { BossModels.CopyBoss(InGame.instance.bridge.Model, from, id, 500); }
            catch (System.ArgumentException) { refused = true; }
            Assert(refused, $"{from} can't be copied to {id}");
        }

        var health = There.health;
        foreach (var boss in TestBossFull.CalledOnes)
        {
            ClearBloons();
            var popped = TestBossFull.Popped;
            yield return InHook(c => AssertEquals(c.SpawnOwned(TestBossFull.CalledOf(boss), 1, 0, -60), 1, $"{boss} is called"));
            yield return WaitFrames(10);
            var one = BloonsOnMap(TestBossFull.CalledOf(boss))[0];
            AssertNear(one.baseScale, 0.5f, 0.001f, $"The size of {boss}");
            Log($"{boss}: health {one.health} of {one.bloonModel.maxHealth}, armour {one.CurrentArmourAmount}");
            AssertEquals((int) one.health, 500, $"The health of {boss}");
            Assert(one.CurrentArmourAmount <= 250, $"{boss} has no armour for a boss's health: {one.CurrentArmourAmount}");
            // Phayze is out of reach for a while at each skull
            var steps = 0;
            for (; steps < 360 && TestBossFull.Popped == popped; steps++)
            {
                // A Lych can't be hurt while the helpers it sends out at a skull live
                foreach (var other in BloonsOnMap().Where(other => other.Pointer != one.Pointer)) other.Destroy();
                if (!one.IsDestroyed) Hurt(one, 60);
                yield return WaitFrames(10);
            }

            Log($"{boss}: popped {TestBossFull.Popped - popped}, {one.health} left, invulnerable {one.IsInvulnerable}, after {steps / 6f:0.0} s");
            AssertEquals(TestBossFull.Popped - popped, 1, $"{boss} is popped");
            AssertEquals((There.health, CustomBossState.HighestDefeatedTier), (health, 0), $"The boss is as before after {boss}");
        }

        AssertEquals(string.Join(" ", TestBossFull.Events), "start spawn1", "No hook of a tier was called");
        yield return ToMainMenu();
    }
}

/// <summary>
/// What is on a boss's model and what the game does with a lent ability (#576) is right after Retry Last Round and in a continued
/// game: the armour that was left, the class it is immune to, the next one at the next skull, and that it is lead and camo
/// </summary>
public class TestBossLentSavedTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return ToMainMenu();
        TestBossFull.Forget();
        TestBossFull.ChangeModel = c =>
        {
            var model = c.GameModel.GetBloon("TestBossFull1");
            BossModels.RemoveHostAbilities(model);
            BossModels.SetSkulls(model, c.GameModel, [0.8f, 0.6f, 0.4f, 0.2f], 1);
            BossModels.LendAbility(model, c.GameModel, HostAbility.DreadbloonArmour, 1, healthShare: 0.1f);
            BossModels.SetProperties(model, BloonProperties.Lead, true);
        };
        yield return StartBossGame(new BossTestSetup(Boss.Boss)
            {Tiers = 1, SpawnRounds = [45], FirstRound = 10, Lives = 50000, BossHealth = 10, BossSpeed = 0.2f}, dcm => dcm.disableMK = true);
        yield return SpawnTier(1);
        yield return WaitFrames(200);
        yield return ToSkull(1);
        yield return WaitFor(() => !There.IsInvulnerable, "The boss can be hurt", 20);
        Hurt(There, 500);
        yield return WaitFrames(10);
        var (armour, immune) = ((float) There.CurrentArmourAmount, There.TowerSetImmunity);
        AssertEquals((armour, immune), (There.bloonModel.maxHealth * 0.1f - 500, TowerSet.Military), "A part of the armour is left, and the class of the first skull");
        // The boss's own, for a time, isn't saved, and the one it took the place of is
        yield return InHook(c => Assert(c.MakeImmune(TowerSet.Magic, 1000) && c.ImmuneTo == TowerSet.Magic, "Immune to magic for a time"));
        yield return SaveRound();
        AssertEquals(There.TowerSetImmunity, TowerSet.Magic, "Still on in the match after the save");

        // Used up after the save: what comes back is what was saved
        Hurt(There, armour);
        yield return WaitFrames(10);
        yield return RetryLastRound();
        yield return AssertBack(armour, immune, "after a retry");
        yield return ContinueSavedGame();
        yield return AssertBack(armour, immune, "in a continued game");

        Hurt(There, armour);
        yield return WaitFrames(10);
        yield return ToSkull(2);
        yield return WaitFrames(20);
        AssertEquals(((float) There.CurrentArmourAmount, There.TowerSetImmunity), (There.bloonModel.maxHealth * 0.1f, TowerSet.Magic), "New armour and the next class at the skull after it");
        yield return ToMainMenu();
    }

    private IEnumerator ToSkull(int skull)
    {
        if (There.HasArmour)
        {
            yield return WaitFor(() => !There.IsInvulnerable, "The boss can be hurt", 20);
            Hurt(There, There.CurrentArmourAmount);
            yield return WaitFrames(5);
        }

        yield return GoToSkull(skull);
        yield return WaitFrames(20);
    }

    private IEnumerator AssertBack(float armour, TowerSet immune, string when)
    {
        yield return WaitFrames(10);
        Log($"{when}: armour {There.CurrentArmourAmount}, immune to {There.TowerSetImmunity}, {There.bloonModel.bloonProperties}, camo {There.bloonModel.isCamo}");
        AssertEquals(((float) There.CurrentArmourAmount, There.TowerSetImmunity), (armour, immune), $"The armour and the class {when}");
        AssertEquals((There.bloonModel.bloonProperties, There.bloonModel.isCamo), (BloonProperties.Lead, true), $"Lead and camo {when}");
    }
}
