using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Projectiles;
using Il2CppAssets.Scripts.Models.Towers.Projectiles.Behaviors;

namespace CustomBossChallenge.Api;

/// <summary>
/// Changing the towers of a match's game model from <see cref="ModCustomBoss.ChangeMatchModel"/> (#443): finding towers and
/// the projectiles that do damage, and putting a damage modifier on them once. What a boss mod otherwise writes by hand for a tag-based
/// damage change.
/// </summary>
internal static class BossTowerModels
{
    /// <summary>The towers of the model that pass <paramref name="where"/>, every upgrade of them</summary>
    internal static List<TowerModel> Towers(GameModel gameModel, Func<TowerModel, bool>? where) =>
        gameModel.towers.Where(tower => tower != null && (where == null || where(tower))).ToList();

    /// <summary>The projectiles of a tower, anywhere in its attacks and abilities, that have a <c>DamageModel</c></summary>
    internal static List<ProjectileModel> DamagingProjectiles(TowerModel tower) =>
        tower.GetDescendants<ProjectileModel>().ToList().Where(projectile => projectile.HasBehavior<DamageModel>()).ToList();

    /// <summary>
    /// Makes the damage of every damaging projectile of the towers that pass <paramref name="where"/> count
    /// <paramref name="multiplier"/> times against bloons with <paramref name="tag"/>. A projectile that has a modifier of this
    /// <paramref name="name"/> already is left as it is, so it is safe to call again.
    /// </summary>
    /// <returns>How many projectiles were changed</returns>
    internal static int AddDamageModifierForTag(GameModel gameModel, Func<TowerModel, bool>? where, string name, string tag, float multiplier)
    {
        var changed = 0;
        foreach (var tower in Towers(gameModel, where))
        {
            foreach (var projectile in DamagingProjectiles(tower))
            {
                if (projectile.GetBehaviors<DamageModifierForTagModel>().Any(modifier => IsNamed(modifier, name))) continue;
                projectile.AddBehavior(new DamageModifierForTagModel(name, tag, multiplier, 0, false, true, false));
                // The game skips the modifiers of a projectile that isn't marked as having any (#532)
                projectile.hasDamageModifiers = true;
                changed++;
            }
        }

        return changed;
    }

    /// <summary>Whether a tower has a damage modifier of this name on a projectile</summary>
    internal static bool HasDamageModifier(TowerModel tower, string name) =>
        tower.GetDescendants<DamageModifierForTagModel>().ToList().Any(modifier => IsNamed(modifier, name));

    /// <summary>
    /// Whether the modifier was made with this name. The game puts the model's type in front of the name it is given
    /// ("DamageModifierForTagModel_MyBossAcid" for "MyBossAcid"), so comparing with the name alone never found one: a second
    /// call added the modifier again, and the damage was multiplied twice.
    /// </summary>
    private static bool IsNamed(DamageModifierForTagModel modifier, string name) =>
        modifier.name == name || modifier.name == nameof(DamageModifierForTagModel) + "_" + name;
}
