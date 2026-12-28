using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss does and when, said once at the start of the match instead of with timers and flags in
/// <see cref="ModCustomBoss.OnTick"/> (#448). Add them to <see cref="BossMatchContext.Abilities"/> in
/// <see cref="ModCustomBoss.OnMatchStart"/>; each is a time and a method that gets the <see cref="BossContext"/>:
/// <code>
/// public override void OnMatchStart(BossMatchContext context) => context.Abilities
///     .AtEachSkull(boss => boss.SpawnOwned(Minion, 5, 10, -30))
///     .Every(8, Chill)
///     .WhenHurt(0.05f, 1, 5, boss => boss.Dash(60))
///     .BelowHealth(0.25f, boss => boss.SetSpeed(1.5f, float.PositiveInfinity));
/// </code>
/// They are for this match and this boss only, run while a tier of it is on the map, and start over with each tier. The hooks
/// are called as well, before them. One that throws is logged and left out for the rest of the match; the others go on.
/// Since CBC 2.19.0.
/// </summary>
public sealed class BossAbilities
{
    private abstract class Ability(string name, Action<BossContext> action)
    {
        public readonly string Name = name;
        public readonly Action<BossContext> Action = action ?? throw new ArgumentNullException(nameof(action));
        public bool Failed;

        /// <summary>A new tier is on the map: nothing is left of the last one's</summary>
        public virtual void Restart()
        {
        }

        public virtual bool IsDue(BossTickContext context) => false;
        public virtual bool IsAt(BossSkullContext skull) => false;
        public virtual bool AtArrival => false;
        public virtual bool AtRoundStart => false;
    }

    private sealed class Arrival(Action<BossContext> action) : Ability("OnArrival", action)
    {
        public override bool AtArrival => true;
    }

    private sealed class Skull(string name, int number, Action<BossContext> action) : Ability(name, action)
    {
        public override bool IsAt(BossSkullContext skull) => number switch
        {
            0 => true,
            < 0 => skull.IsLast,
            _ => skull.Skull == number
        };
    }

    private sealed class Interval(Func<BossContext, float> seconds, float first, Action<BossContext> action) : Ability("Every", action)
    {
        private readonly BossTimer timer = new();

        public override void Restart() => timer.Stop();

        public override bool IsDue(BossTickContext context)
        {
            if (!timer.IsRunning) timer.Start(context.Frame, first >= 0 ? first : Seconds(context));
            if (!timer.IsDue(context.Frame)) return false;
            timer.Start(context.Frame, Seconds(context));
            return true;
        }

        /// <summary>At least a frame, or the ability would be due again and again in the same one</summary>
        private float Seconds(BossContext context) => Math.Max(1f / BossTimer.FramesPerSecond, seconds(context));
    }

    private sealed class Hurt(float share, float within, float cooldown, Action<BossContext> action) : Ability("WhenHurt", action)
    {
        private readonly BossTimer rest = new();

        public override void Restart() => rest.Stop();

        public override bool IsDue(BossTickContext context)
        {
            if (rest.IsRunning && !rest.IsDue(context.Frame)) return false;
            if (context.HealthLost <= 0 || context.DamageShareInLast(within) < share) return false;
            // At least as long as the hits are counted, so the hits of one time don't make the next
            rest.Start(context.Frame, Math.Max(cooldown, within));
            return true;
        }
    }

    private sealed class Below(float share, Action<BossContext> action) : Ability("BelowHealth", action)
    {
        private bool? wasAbove;

        public override void Restart() => wasAbove = null;

        public override bool IsDue(BossTickContext context)
        {
            var above = context.HealthShare > share;
            // One that is below when it is first seen, as in a continued game, did it before
            if (above || wasAbove == null)
            {
                wasAbove ??= above;
                return false;
            }

            if (wasAbove == false) return false;
            wasAbove = false;
            return true;
        }
    }

    private sealed class Round(Action<BossContext> action) : Ability("EachRound", action)
    {
        public override bool AtRoundStart => true;
    }

    private sealed class Broken(Action<BossContext> action) : Ability("WhenShieldBroken", action)
    {
        public override bool IsDue(BossTickContext context) => context.ShieldBroken;
    }

    private readonly List<Ability> all = [];
    private int tier;

    internal BossAbilities()
    {
    }

    /// <summary>How many there are</summary>
    public int Count => all.Count;

    /// <summary>Takes them all away, such as to give the boss others</summary>
    public void Clear() => all.Clear();

    /// <summary>When a tier of the boss arrives; not for one that is on the map already in a continued game</summary>
    public BossAbilities OnArrival(Action<BossContext> action) => Add(new Arrival(action));

    /// <summary>At every skull of a tier, as <see cref="ModCustomBoss.OnSkull"/></summary>
    public BossAbilities AtEachSkull(Action<BossContext> action) => Add(new Skull("AtEachSkull", 0, action));

    /// <summary>At one skull of a tier, counted from 1. A setup can have fewer skulls than that: then it is never done.</summary>
    public BossAbilities AtSkull(int skull, Action<BossContext> action) =>
        Add(new Skull("AtSkull", skull >= 1 ? skull : throw new ArgumentOutOfRangeException(nameof(skull), skull, "Skulls count from 1"), action));

    /// <summary>At the last skull of a tier, however many the setup gives it</summary>
    public BossAbilities AtLastSkull(Action<BossContext> action) => Add(new Skull("AtLastSkull", -1, action));

    /// <summary>
    /// Every some seconds while a tier is on the map, counted in simulation frames, the first time after as many. The time
    /// starts over with each tier, and after a retry or in a continued game.
    /// </summary>
    public BossAbilities Every(float seconds, Action<BossContext> action) =>
        Every(seconds > 0 ? _ => seconds : throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The time is above 0"), action);

    /// <summary>
    /// The same with a time that can be another for each tier: <c>Every(boss => boss.Elite ? 6 : 9, Chill)</c>. Asked each time
    /// it starts to count.
    /// </summary>
    public BossAbilities Every(Func<BossContext, float> seconds, Action<BossContext> action) =>
        Add(new Interval(seconds ?? throw new ArgumentNullException(nameof(seconds)), -1, action));

    /// <summary>The same as <see cref="Every(float, Action{BossContext})"/>, the first time <paramref name="first"/> seconds after the tier arrived</summary>
    public BossAbilities Every(float seconds, float first, Action<BossContext> action) =>
        Add(new Interval(seconds > 0 ? _ => seconds : throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The time is above 0"), Math.Max(0, first), action));

    /// <summary>
    /// When the boss has lost <paramref name="share"/> of its health (0.05 for a twentieth) within
    /// <paramref name="withinSeconds"/> (at most 60), and then not again for <paramref name="cooldownSeconds"/>
    /// </summary>
    public BossAbilities WhenHurt(float share, float withinSeconds, float cooldownSeconds, Action<BossContext> action) =>
        Add(new Hurt(share > 0 ? share : throw new ArgumentOutOfRangeException(nameof(share), share, "A share is above 0"), withinSeconds, cooldownSeconds, action));

    /// <summary>Once in a tier, when its health has come down to <paramref name="share"/> of its most</summary>
    public BossAbilities BelowHealth(float share, Action<BossContext> action) =>
        Add(new Below(share is > 0 and < 1 ? share : throw new ArgumentOutOfRangeException(nameof(share), share, "A share is between 0 and 1"), action));

    /// <summary>
    /// When the shield from <see cref="BossContext.AddShield(float)"/> is broken, by hits or by
    /// <see cref="BossContext.DrainShield"/>; not when its time runs out
    /// </summary>
    public BossAbilities WhenShieldBroken(Action<BossContext> action) => Add(new Broken(action));

    /// <summary>When a round begins while the boss is on the map; not the round it comes in, which has <see cref="OnArrival"/></summary>
    public BossAbilities EachRound(Action<BossContext> action) => Add(new Round(action));

    private BossAbilities Add(Ability ability)
    {
        all.Add(ability);
        return this;
    }

    /// <summary>What failed is told with its name, and left out from then on</summary>
    internal delegate void Tell(string ability, Exception e);

    internal void Tick(BossTickContext context, Tell tell)
    {
        if (all.Count == 0) return;
        if (context.OwnBoss == null)
        {
            Restart(0);
            return;
        }

        Restart(context.Tier);
        if (context.OwnBoss.health > 0) Run(ability => ability.IsDue(context), context, tell);
    }

    internal void AtSkull(BossSkullContext context, Tell tell)
    {
        Restart(context.Tier);
        Run(ability => ability.IsAt(context), context, tell);
    }

    internal void Arrived(BossTierContext context, Tell tell)
    {
        Restart(context.Tier);
        Run(ability => ability.AtArrival, context, tell);
    }

    internal void RoundStarted(BossMatchContext context, Tell tell)
    {
        if (context.OwnBoss is {health: > 0}) Run(ability => ability.AtRoundStart, context, tell);
    }

    private void Restart(int newTier)
    {
        if (tier == newTier) return;
        tier = newTier;
        foreach (var ability in all) ability.Restart();
    }

    private void Run(Func<Ability, bool> isNow, BossContext context, Tell tell)
    {
        // A copy: an ability may add or take away others
        foreach (var ability in all.ToArray())
        {
            if (ability.Failed) continue;
            try
            {
                if (isNow(ability)) ability.Action(context);
            }
            catch (Exception e)
            {
                ability.Failed = true;
                tell(ability.Name, e);
            }
        }
    }
}
