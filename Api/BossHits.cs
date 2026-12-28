using System.Linq;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>A hit from no tower, for tests and the developer console</summary>
internal static class BossHits
{
    /// <summary>
    /// Hits a bloon for this much, whatever it is immune to. Its shield, and what makes a boss unhurtable for a moment, count as
    /// for any hit.
    /// </summary>
    internal static void Hurt(Bloon bloon, float damage) => bloon.Damage(damage, null, false, false, false, null,
        Il2Cpp.BloonProperties.None, Il2Cpp.BloonProperties.None, false, true, true, false, new Il2CppSystem.Nullable<int>());

    /// <summary>
    /// Hits a boss that is to be beaten. After a skull, a boss with Lych as its host can't be hurt while one of its three helpers is on
    /// the map (measured), so without towers they are hit first.
    /// </summary>
    internal static void HurtPastHelpers(Bloon boss, float damage)
    {
        if (boss.IsInvulnerable)
        {
            foreach (var helper in InGame.instance.GetBloons().ToArray().Where(bloon => bloon.bloonModel.baseId.StartsWith("MiniLych")))
            {
                Hurt(helper, helper.health);
            }
        }

        Hurt(boss, damage);
    }
}
