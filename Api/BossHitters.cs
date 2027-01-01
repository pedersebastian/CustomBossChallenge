using System;
using System.Linq;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>
/// Which class of towers hurts a boss, and for how long, since its last skull (#576). From the damage the game counts for each
/// tower, looked at once a second and when it is asked for: a patch on every hit would cost the busiest rounds.
/// </summary>
internal sealed class BossHitters
{
    /// <summary>The classes that count: a hero, a power and what a paragon is besides its class are none of them</summary>
    internal const TowerSet Classes = TowerSet.AllMonkeyTowerSets;

    /// <summary>One of the four classes, and nothing with it</summary>
    internal static bool IsOneClass(TowerSet towers) =>
        towers is TowerSet.Primary or TowerSet.Military or TowerSet.Magic or TowerSet.Support;

    private readonly ClassDamage damage = new();

    /// <summary>The boss it is about, kept so another bloon can't get its address</summary>
    private Bloon? boss;
    private long since, looked;

    /// <summary>A simulation frame with the boss on the map, or null without it</summary>
    internal void Step(Bloon? own, long frame)
    {
        if (own == null)
        {
            if (boss == null) return;
            boss = null;
            damage.Forget();
            return;
        }

        if (!Follows(own))
        {
            boss = own;
            since = frame;
            damage.Forget();
            Look(frame);
        }
        else if (frame - looked >= BossTimer.FramesPerSecond) Look(frame);
    }

    /// <summary>The skulls of this frame have been told: what comes now is for the next one</summary>
    internal void PastSkull(long frame)
    {
        Look(frame);
        damage.Restart();
        since = frame;
    }

    private bool Follows(Bloon? own) => own != null && boss != null && boss.Pointer == own.Pointer;

    private void Look(long frame)
    {
        looked = frame;
        if (InGame.instance == null) return;
        // What a sentry does is in its Engineer's number too
        damage.Look(InGame.instance.GetTowers().ToArray().Where(tower => tower is {IsDestroyed: false} && tower.towerModel is {isSubTower: false})
            .Select(tower => ((long) tower.Id.Raw, (int) (tower.towerModel.towerSet & Classes), tower.damageDealt)));
    }

    internal long DamageFrom(Bloon? own, TowerSet classes, long frame)
    {
        if (!Follows(own)) return 0;
        Look(frame);
        return damage.Of((int) (classes & Classes));
    }

    internal TowerSet Most(Bloon? own, long frame)
    {
        if (!Follows(own)) return TowerSet.None;
        Look(frame);
        return (TowerSet) damage.Most();
    }

    internal float SecondsSinceSkull(Bloon? own, long frame) => Follows(own) ? Math.Max(0, frame - since) / (float) BossTimer.FramesPerSecond : 0;
}
