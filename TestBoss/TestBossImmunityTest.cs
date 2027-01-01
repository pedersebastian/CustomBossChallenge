using System.Collections;
using System.Linq;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// A boss that a class of towers doesn't hurt for a time (#576), by what real towers do to it, and the class that hurts it most, which
/// is what one that learns goes by
/// </summary>
public class TestBossImmunityTest : ToolkitTestBase
{
    /// <summary>What the game says the towers of the last <see cref="Shoot"/> did, to the boss and to the other bloons</summary>
    private long dealt;

    private const string Dart = "DartMonkey-030", Wizard = "WizardMonkey-300";

    protected override IEnumerator RunWithBoss()
    {
        var atSkulls = new System.Collections.Generic.List<(TowerSet Most, long Magic, float Seconds)>();
        yield return StartMatch(1000, () => TestBossFull.AddAbilities = abilities => abilities.AtEachSkull(boss =>
        {
            atSkulls.Add((boss.HardestHittingClass, boss.DamageFrom(TowerSet.Magic), boss.SecondsSinceSkull));
            // The boss freezes the towers near it at a skull, and here they are to go on
            boss.ReleaseTowers();
        }));
        yield return InHook(c =>
        {
            c.SetSpeed(0, float.PositiveInfinity);
            AssertEquals((c.ImmuneTo, c.ImmuneSecondsLeft, c.EndImmune()), (TowerSet.None, 0f, false), "Nothing yet");
            Assert(!c.MakeImmune(TowerSet.None, 5) && !c.MakeImmune(TowerSet.Hero, 5) && !c.MakeImmune(TowerSet.Magic, 0), "Nothing to be immune to, or for no time");
            Assert(!c.MakeImmune(TowerSet.Magic | TowerSet.Primary, 5), "The game can't do two: neither would count");
        });

        // What the game says of a hero, a paragon and a sentry, which the classes are read from
        var model = InGame.instance.bridge.Model;
        foreach (var id in new[] {Dart, Wizard, "Quincy", "DartMonkey-Paragon", "WizardMonkey-Paragon", "Sentry"})
        {
            if (model.towers.FirstOrDefault(tower => tower.name == id) is { } tower) Log($"{id}: {tower.towerSet}");
        }

        long dart = 0, wizard = 0;
        yield return Shoot(Dart, lost => dart = lost);
        yield return Shoot(Wizard, lost => wizard = lost);
        Assert(dart > 20 && wizard > 20, $"Both hurt it: {dart} and {wizard}");

        yield return InHook(c =>
        {
            Assert(c.MakeImmune(TowerSet.Magic, 1000), "Immune");
            AssertEquals(c.ImmuneTo, TowerSet.Magic, "To magic");
            AssertNear(c.ImmuneSecondsLeft, 1000, 1, "For its time");
        });
        yield return Shoot(Wizard, lost => AssertEquals(lost, 0L, "A Wizard does nothing"));
        yield return Shoot(Dart, lost => Assert(lost > dart / 2, $"A Dart Monkey does as before: {lost}, {dart} without"));
        yield return InHook(c => Assert(c.MakeImmune(TowerSet.Primary, float.PositiveInfinity), "Another in its place"));
        yield return InHook(c => AssertEquals((c.ImmuneTo, c.ImmuneSecondsLeft), (TowerSet.Primary, float.PositiveInfinity), "The new one"));
        yield return Shoot(Dart, lost => AssertEquals(lost, 0L, "Now a Dart Monkey does nothing"));
        yield return Shoot(Wizard, lost => Assert(lost > wizard / 2, $"And a Wizard does: {lost}, {wizard} without"));
        yield return InHook(c =>
        {
            Assert(c.EndImmune() && !c.EndImmune(), "Ended, once");
            AssertEquals(c.ImmuneTo, TowerSet.None, "Nothing left");
            c.MakeImmune(TowerSet.Magic, 1);
        });
        yield return WaitFrames(70);
        yield return InHook(c => AssertEquals((c.ImmuneTo, c.ImmuneSecondsLeft), (TowerSet.None, 0f), "Over after its second"));

        // The game's own is put back after it, also when the game changes it meanwhile
        There.ApplyTowerSetImmunity(TowerSet.Military);
        yield return InHook(c => c.MakeImmune(TowerSet.Magic, 1));
        yield return InHook(c => AssertEquals(c.ImmuneTo, TowerSet.Magic, "In the place of the game's"));
        There.ApplyTowerSetImmunity(TowerSet.Support);
        yield return WaitFrames(3);
        yield return InHook(c => AssertEquals(c.ImmuneTo, TowerSet.Magic, "Still the boss's when the game sets another"));
        yield return WaitFrames(70);
        yield return InHook(c => AssertEquals(c.ImmuneTo, TowerSet.Support, "The game's new one when it is over"));
        There.ApplyTowerSetImmunity(TowerSet.None);

        // The damage by class since the last skull; a tower that is sold has done what it did
        yield return GoToSkull(1);
        yield return WaitFor(() => !There.IsInvulnerable, "The skull over", 20);
        yield return InHook(c => AssertEquals((c.HardestHittingClass, c.DamageFrom(TowerSet.AllMonkeyTowerSets)), (TowerSet.None, 0L), "Nothing since the skull"));
        yield return Shoot(Wizard, _ => { }, 360);
        var magic = dealt;
        yield return Shoot(Dart, _ => { }, 30);
        var primary = dealt;
        yield return InHook(c =>
        {
            AssertEquals(c.HardestHittingClass, TowerSet.Magic, "Magic hurt it most");
            Log($"Magic {c.DamageFrom(TowerSet.Magic)}, {magic} by the towers; Primary {c.DamageFrom(TowerSet.Primary)}, {primary} by the towers");
            AssertEquals((c.DamageFrom(TowerSet.Magic), c.DamageFrom(TowerSet.Primary)), (magic, primary), "What the towers did, also after they are sold");
            AssertEquals(c.DamageFrom(TowerSet.Primary | TowerSet.Magic), c.DamageFrom(TowerSet.Primary) + c.DamageFrom(TowerSet.Magic), "Two together");
        });
        yield return GoToSkull(2);
        AssertEquals(atSkulls.Count, 2, "Told at each skull");
        AssertEquals((atSkulls[0].Most, atSkulls[1].Most), (TowerSet.Primary, TowerSet.Magic), $"The class before each: {string.Join(" ", atSkulls)}");
        Assert(atSkulls[1].Seconds is > 3 and < 120, $"The seconds since the skull before: {atSkulls[1].Seconds}");

        // An Engineer's sentries are towers of their own: what they do is counted once
        yield return WaitFor(() => !There.IsInvulnerable, "The skull over", 20);
        long support = 0;
        yield return InHook(c => support = c.DamageFrom(TowerSet.Support));
        ClearBloons();
        var health = (long) There.health;
        PlaceTower("EngineerMonkey-100", There.Position.X + 22, There.Position.Y + 24);
        for (var i = 0; i < 90; i++)
        {
            yield return WaitFrames(10);
            ClearBloons();
        }

        yield return InHook(c =>
        {
            foreach (var tower in c.AllTowers(true)) Log($"{tower.towerModel.name} ({tower.towerModel.towerSet}) did {tower.damageDealt}, a sub tower: {tower.towerModel.isSubTower}");
            support = c.DamageFrom(TowerSet.Support) - support;
            Log($"Support {support}, the boss lost {health - There.health}");
            Assert(c.AllTowers(true).Any(tower => tower.towerModel.isSubTower), "It has made a sentry");
            AssertEquals(support, c.AllTowers(false).Sum(tower => tower.damageDealt), "The Engineer's number, which has its sentries' in it");
            AssertNear(support, health - There.health, 5, "And what the boss lost");
        });

        // A match without its boss on the map
        There.Destroy();
        yield return WaitFor(() => BossOnMap == null, "The boss gone", 20);
        if (!InGame.instance.bridge.Simulation.GameOver)
        {
            yield return InHook(c => AssertEquals((c.ImmuneTo, c.MakeImmune(TowerSet.Magic, 1), c.HardestHittingClass, c.DamageFrom(TowerSet.Magic), c.SecondsSinceSkull),
                (TowerSet.None, false, TowerSet.None, 0L, 0f), "Without a boss"));
        }

        yield return ToMainMenu();
    }

    /// <summary>What the boss loses to two towers of a kind in some frames, and lets what they shot last hit before it goes on</summary>
    private IEnumerator Shoot(string id, System.Action<long> lost, int frames = 180)
    {
        ClearBloons();
        var before = (long) There.health;
        var towers = new[] {(-22, 24), (22, 24)}.Select(at => PlaceTower(id, There.Position.X + at.Item1, There.Position.Y + at.Item2)).ToList();
        for (var i = 0; i < frames; i += 10)
        {
            yield return WaitFrames(10);
            ClearBloons();
        }

        // The damage is counted before it is sold, as in a real match, where a second goes by
        yield return InHook(c =>
        {
            c.DamageFrom(TowerSet.Magic);
            dealt = towers.Sum(tower => tower.damageDealt);
        });
        foreach (var tower in towers) yield return SellTower(tower);
        yield return WaitFrames(60);
        Log($"{id}: {before - There.health}, {dealt} by the towers' own count, immune to {There.TowerSetImmunity}");
        lost(before - There.health);
    }
}
