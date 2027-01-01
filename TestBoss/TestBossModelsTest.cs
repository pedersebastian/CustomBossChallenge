using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Triggers;
using Il2CppAssets.Scripts.Models.Effects;
using Il2CppAssets.Scripts.Unity;

namespace CustomBossChallenge.TestBoss;

/// <summary>Building models with <see cref="BossModels"/>, on copies of the game's: nothing of the game's own is changed</summary>
public class TestBossModelsTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var game = Game.instance.model;
        foreach (var host in new[] {"Bloonarius", "Lych", "Vortex", "Dreadbloon", "Phayze", "Blastapopoulos"})
        {
            foreach (var tier in new[] {"1", "Elite5"})
            {
                var own = game.GetBloon(host + tier);
                var before = own.behaviors.Length;
                var model = BossModels.Copy(game, host + tier, "CopyOf" + host);
                AssertEquals((model.id, model.name, model._name), ("CopyOf" + host, "CopyOf" + host, "CopyOf" + host), "The id is in all three");
                var removed = BossModels.RemoveHostAbilities(model);
                Log($"{host}{tier}: {removed} of {before} taken away, left: {string.Join(" ", model.behaviors.Select(b => b.GetIl2CppType().Name))}");
                Assert(removed > 0 && model.behaviors.Length == before - removed, $"{host}'s abilities are taken away: {removed} of {before}");
                AssertEquals(ModCustomBoss.SkullsOf(model)?.Length ?? 0, 0, $"{host} has no skulls left");
                AssertEquals(model.GetBehaviors<BloonBehaviorTriggerModel>().Count(), 0, "No triggers");

                BossModels.SetSkulls(model, game, [0.25f, 0.75f, 0.5f], 2);
                AssertEquals(string.Join(" ", ModCustomBoss.SkullsOf(model)!), "0.75 0.5 0.25", "Its new skulls");
                var actions = model.behaviors.Length;
                BossModels.SetSkulls(model, game, [0.5f], 2);
                AssertEquals(string.Join(" ", ModCustomBoss.SkullsOf(model)!), "0.5", "Its skulls, set again");
                AssertEquals(model.behaviors.Length, actions, "The old ones are gone");
                BossModels.SetSkulls(model, game, [], 2);
                AssertEquals(model.behaviors.Length, before - removed, "None at all");
                AssertEquals(own.behaviors.Length, before, $"The game's own {host} is as it was");
            }
        }

        // The abilities a boss can lend (#576), as every tier of their owners has them
        foreach (var (ability, names) in new[]
                 {
                     (HostAbility.VortexStun, "CreateStunEffect PlayStunSound StunTowers"),
                     (HostAbility.PhayzeShield, "CamoShield ReArmourSound"),
                     (HostAbility.DreadbloonArmour, "ApplyImmunity GenerateArmour PlayReArmourSound")
                 })
        {
            foreach (var elite in new[] {false, true})
            {
                for (var tier = 1; tier <= 5; tier++)
                {
                    var what = $"{ability} of {(elite ? "Elite " : "")}tier {tier}";
                    var model = BossModels.Copy(game, "Bloonarius1", "CopyOfBloonarius");
                    BossModels.RemoveHostAbilities(model);
                    BossModels.SetSkulls(model, game, [0.9f, 0.8f, 0.7f, 0.6f, 0.5f, 0.4f, 0.3f, 0.2f], 2);
                    Assert(BossModels.LendAbility(model, game, ability, tier, elite), $"{what} is lent");
                    var lent = model.GetBehaviors<BloonBehaviorActionModel>().Select(action => action.actionId).Where(id => id.StartsWith("CbcLent"))
                        .Select(id => id["CbcLent".Length..]).OrderBy(id => id, System.StringComparer.Ordinal);
                    AssertEquals(string.Join(" ", lent), names, $"The actions of {what}");
                    var trigger = model.GetBehaviors<HealthPercentTriggerModel>().Single();
                    Assert(names.Split(' ').All(name => trigger.actionIds.Contains("CbcLent" + name)), $"They are done at its skulls: {string.Join(" ", trigger.actionIds.ToArray())}");
                    foreach (var immunity in model.GetBehaviors<ApplyTowerSetImmunityModel>())
                    {
                        Assert(immunity.immunities.Length >= 9, $"A class for its arrival and each of its eight skulls, {what}: {immunity.immunities.Length}");
                    }
                }
            }
        }

        var minion = BossModels.Copy(game, "Ceramic", "CopyOfCeramic");
        var tags = minion.tags.Length;
        BossModels.AddTag(minion, "MyTag");
        BossModels.AddTag(minion, "MyTag");
        AssertEquals(minion.tags.Length, tags + 1, "The tag, once");
        BossModels.SetSpeed(minion, 60);
        AssertEquals((minion.speed, minion.speedFrames), (60f, 1f), "The speed, in both fields");
        BossModels.Tint(minion, UnityEngine.Color.red);
        BossModels.Tint(minion, new UnityEngine.Color(1, 0.8f, 0.2f));
        var tints = minion.GetBehaviors<ColorModel>().ToList();
        AssertEquals((tints.Count, tints[0].red, tints[0].green, tints[0].blue), (1, 1f, 0.8f, 0.2f), "Its colour, the last one");
        Assert(BossModels.SoundLike(minion, game, "Zomg"), "The game has a ZOMG");
        AssertEquals(minion.GetBehaviors<PopEffectModel>().Count(), game.GetBloon("Zomg").GetBehaviors<PopEffectModel>().Count(), "The ZOMG's pops");
        Assert(!BossModels.SoundLike(minion, game, "NoSuchBloon"), "The game has no such bloon");
        AssertRefused(() => BossModels.Copy(game, "NoSuchBloon", "X"), "A bloon that isn't there");
        AssertRefused(() => BossModels.SetSkulls(minion, game, [0.5f, 1f], 2), "A skull at full health");
        Assert(!game.DoesBloonExist("CopyOfCeramic") && game.GetBloon("Ceramic").tags.Length == tags, "The game's own model is as it was");
        yield return null;
    }

    private void AssertRefused(System.Action action, string what)
    {
        try
        {
            action();
        }
        catch (System.ArgumentException e)
        {
            Log($"{what}: {e.Message}");
            return;
        }

        Fail(what + " should be refused");
    }
}
