using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Projectiles.Behaviors;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// <c>AddDamageModifierForTag</c> changes the damage the boss takes (#532), measured by its health: the same Dart Monkey with
/// and without the modifier. The game skips the modifiers of a projectile that isn't marked as having any, which a
/// Dart Monkey's isn't, so a modifier that is only there does nothing.
/// </summary>
public class TestBossDamageModifierTest : BossModTest
{
    private const int Damage = 20;
    private const int Hits = 4;

    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        try
        {
            Assert(Game.instance.model.GetTowerFromId("DartMonkey").GetWeapons().All(weapon => !weapon.projectile.hasDamageModifiers),
                "The game's Dart Monkey has no damage modifiers of its own, or this test shows nothing");

            var boss = ModContent.GetInstance<TestBossFull>();
            TestBossFull.Forget();
            var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 5000};
            yield return StartBossGame(setup, dcm => dcm.disableMK = true);
            var model = InGame.instance.bridge.Model.GetTowerFromId("DartMonkey");
            Assert(TestBossFull.DartHasModifier, "The boss gave the match's Dart Monkey its modifier");
            yield return WaitForTier(1);
            Assert(BossOnMap!.bloonModel.tags.Contains(boss.BossName), "The boss has the tag the modifier is for");

            // The match's own model is changed, as the game makes a tower from that one and not from a copy it is given
            MakeWeak(model);
            var (changed, plain) = (new List<int>(), new List<int>());
            yield return HitsOf(model, changed);
            foreach (var weapon in model.GetWeapons()) weapon.projectile.RemoveBehaviors<DamageModifierForTagModel>();
            yield return HitsOf(model, plain);
            AssertHits(plain, Damage, "without the modifier");
            AssertHits(changed, Damage * 2, "with the modifier of 2");
            yield return ToMainMenu();
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }

    private void AssertHits(List<int> hits, int each, string what) =>
        AssertEquals(string.Join(",", hits), string.Join(",", Enumerable.Repeat(each, Hits)), $"The hits {what}: {string.Join(", ", hits)}");

    /// <summary>It reaches the whole map and hits once a second, for so little that the boss lives through it</summary>
    private static void MakeWeak(TowerModel tower)
    {
        MakeStrong(tower);
        foreach (var weapon in tower.GetWeapons())
        {
            weapon.rate = 1;
            weapon.projectile.GetDamageModel().damage = Damage;
        }
    }

    /// <summary>Places the tower, notes what the boss loses at each hit, and takes the tower away</summary>
    private IEnumerator HitsOf(TowerModel model, List<int> hits)
    {
        CreateTowerAt(InGame.instance.bridge, Vector2.zero, model, costOverride: 0);
        var health = AssertNotNull(BossOnMap, "The boss is on the map")!.health;
        yield return WaitForEachFrame(() =>
        {
            if (BossOnMap is not { } boss) return true;
            if (boss.health < health) hits.Add(health - boss.health);
            health = boss.health;
            return hits.Count >= Hits;
        }, $"{Hits} hits on the boss", 30);

        foreach (var tower in InGame.instance.GetTowers().ToArray()) tower.Destroy();
        // The last dart may still be in the air
        yield return new WaitForSecondsRealtime(1);
    }
}
