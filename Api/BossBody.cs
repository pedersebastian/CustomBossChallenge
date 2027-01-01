using System;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss does to itself for a time: a shield, another speed, not being hurt at all or by a class of towers, and moving along its track. One boss is on
/// the map at a time, so there is one of each; CBC steps them every simulation frame and forgets them when the boss is gone
/// or the match ends.
/// </summary>
internal static class BossBody
{
    /// <summary>The id of the armour layer that is CBC's shield, so one of the boss's own model is let be</summary>
    internal const string ShieldLayer = "CbcBossShield";

    /// <summary>The boss all of this is about, or zero</summary>
    private static IntPtr body;

    /// <summary>Kept so the pointer above can't be another bloon's while it is asked about</summary>
    private static Bloon? held;

    private static readonly BossTimer ShieldTime = new();
    private static bool shieldEndless;

    /// <summary>What was left of the shield when the last frame ended, or 0 without one</summary>
    private static int hadShield;

    /// <summary>What was drained of it and isn't a whole point yet: armour is whole numbers</summary>
    private static double owed;

    /// <summary>Whether the shield was broken since the last simulation frame: hit or drained to nothing, not taken away and not over</summary>
    internal static bool ShieldBroken { get; private set; }
    private static readonly BossTimer SpeedTime = new();
    private static float speed = 1;

    /// <summary>The game's own multiplier for the boss's way along the track, and what it is with the speed on top</summary>
    private static float track = 1, set = 1;
    private static readonly BossTimer SafeTime = new();

    /// <summary>
    /// Whether the game has set the same on the boss, as while it arrives. What it does at a skull is a mutator, which goes on by
    /// itself next to this.
    /// </summary>
    private static bool gameSafe;

    private static readonly BossTimer ImmuneTime = new();

    /// <summary>
    /// The class of towers that doesn't hurt it: what the boss asked for, and the game's own under it (the armour of one with Dreadbloon
    /// as its host)
    /// </summary>
    private static TowerSet immune, gameImmune;

    /// <summary>The boss is there to do something to</summary>
    private static bool IsThere(Bloon? boss) => boss is {IsDestroyed: false} && boss.health > 0 && boss.bloonModel != null;

    /// <summary>Forgets what another boss had, when this is the first thing done to this one</summary>
    private static void Take(Bloon boss)
    {
        if (body == boss.Pointer) return;
        Clear();
        body = boss.Pointer;
        held = boss;
    }

    private static bool IsOurs(Bloon? boss) => boss != null && body == boss.Pointer;

    /// <summary>The match is over, or another boss came: nothing is left of what was done to the last one</summary>
    internal static void Clear()
    {
        body = IntPtr.Zero;
        held = null;
        ShieldTime.Stop();
        SpeedTime.Stop();
        SafeTime.Stop();
        ImmuneTime.Stop();
        immune = gameImmune = TowerSet.None;
        shieldEndless = ShieldBroken = false;
        hadShield = 0;
        owed = 0;
        speed = track = set = 1;
    }

    /// <summary>
    /// A simulation frame begins, before the hooks: what has run out ends, and what the game has changed meanwhile is put right
    /// </summary>
    internal static void Step(Bloon? boss, long frame)
    {
        ShieldBroken = false;
        if (held == null)
        {
            // A continued game brings the shield without a time back with the boss
            if (boss is not {HasArmour: true} || !IsThere(boss) || Layer(boss) is not {amount: > 0} saved) return;
            Take(boss);
            shieldEndless = true;
            hadShield = saved.amount;
        }

        if (boss == null || !IsOurs(boss) || !IsThere(boss))
        {
            Clear();
            return;
        }

        if (hadShield > 0)
        {
            hadShield = Math.Max(0, Layer(boss)?.amount ?? 0);
            if (hadShield == 0)
            {
                ShieldBroken = true;
                RemoveShield(boss);
                EndShield();
            }
        }

        if (ShieldTime.Fire(frame)) RemoveShield(boss);
        // The game turns it off by itself when a skull's own is over
        if (SafeTime.IsRunning && !boss.isInvunerable) gameSafe = false;
        if (SafeTime.Fire(frame)) boss.isInvunerable = gameSafe;
        else if (SafeTime.IsRunning) boss.isInvunerable = true;

        if (SpeedTime.Fire(frame)) Slacken(boss);
        else if (SpeedTime.IsRunning) Hasten(boss);

        if (ImmuneTime.Fire(frame)) Bare(boss);
        else if (ImmuneTime.IsRunning) Cover(boss);
    }

    /// <summary>
    /// Puts the speed on top of the multiplier the game has on the boss, measured (58.2) to go straight into how far it gets.
    /// One that isn't what was set here is the game's own, new since then.
    /// </summary>
    private static void Hasten(Bloon boss)
    {
        if (boss.trackSpeedMultiplier != set) track = boss.trackSpeedMultiplier;
        boss.trackSpeedMultiplier = set = track * speed;
    }

    private static void Slacken(Bloon boss)
    {
        if (boss.trackSpeedMultiplier == set) boss.trackSpeedMultiplier = track;
        speed = track = set = 1;
    }

    internal static float Heal(Bloon? boss, float amount)
    {
        if (!IsThere(boss) || !(amount > 0)) return 0;
        var before = boss!.health;
        var after = (int) Math.Min(boss.bloonModel.maxHealth, Math.Floor(before + (double) amount));
        if (after <= before) return 0;
        boss.SetHealth(after);
        return boss.health - before;
    }

    // ---- Shield ----

    private static BloonArmour? Layer(Bloon? boss)
    {
        if (boss?.armour == null) return null;
        foreach (var layer in boss.armour)
        {
            if (layer.id == ShieldLayer) return layer;
        }

        return null;
    }

    internal static float AddShield(Bloon? boss, float amount, float seconds, long frame)
    {
        if (!IsThere(boss)) return 0;
        if (!(amount > 0) || !(seconds > 0)) return Shield(boss);

        Take(boss!);
        var layer = Layer(boss);
        if (layer is not {amount: > 0})
        {
            Drop(boss!);
            // The game multiplies a new layer by the match's Boss Health, so the real amount is set after it
            boss!.AddArmourLayer(new BloonArmour {id = ShieldLayer, amount = 1000, original = 1000});
            layer = Layer(boss);
            if (layer == null) return 0;
            layer.amount = layer.original = 0;
            EndShield();
        }

        layer.amount = (int) Math.Min(int.MaxValue / 2, Math.Ceiling(layer.amount + (double) amount));
        layer.original = Math.Max(layer.original, layer.amount);
        hadShield = layer.amount;

        if (float.IsPositiveInfinity(seconds)) shieldEndless = true;
        if (shieldEndless) ShieldTime.Stop();
        else if (!ShieldTime.IsRunning || frame + BossTimer.Frames(seconds) > ShieldTime.DueFrame) ShieldTime.Start(frame, seconds);
        return layer.amount;
    }

    /// <summary>Takes CBC's layer out of the boss's armour and leaves the others in their order</summary>
    private static bool Drop(Bloon boss)
    {
        if (boss.armour == null) return false;
        var had = false;
        for (var i = boss.armour.Count; i > 0; i--)
        {
            var first = boss.armour.Dequeue();
            if (first.id == ShieldLayer) had |= first.amount > 0;
            else boss.armour.Enqueue(first);
        }

        return had;
    }

    internal static bool RemoveShield(Bloon? boss)
    {
        if (boss == null || boss.IsDestroyed || !Drop(boss)) return false;
        if (IsOurs(boss)) EndShield();
        boss.UpdateArmourDamageState();
        return true;
    }

    /// <summary>There is no shield now, and nobody is to be told that it broke</summary>
    private static void EndShield()
    {
        ShieldTime.Stop();
        shieldEndless = false;
        hadShield = 0;
        owed = 0;
    }

    internal static float DrainShield(Bloon? boss, float amount)
    {
        if (!IsThere(boss) || Layer(boss) is not {amount: > 0} layer) return 0;
        if (!(amount > 0)) return layer.amount;
        owed += amount;
        var whole = (int) Math.Min(owed, layer.amount);
        owed -= whole;
        // At nothing it is broken, which the next frame tells
        layer.amount -= whole;
        return layer.amount;
    }

    internal static float Shield(Bloon? boss) => boss is {IsDestroyed: false} ? Math.Max(0, Layer(boss)?.amount ?? 0) : 0;

    internal static float MaxShield(Bloon? boss) => boss is {IsDestroyed: false} && Layer(boss) is {amount: > 0} layer ? layer.original : 0;

    internal static float ShieldSecondsLeft(Bloon? boss, long frame) => Shield(boss) <= 0 ? 0 :
        IsOurs(boss) && ShieldTime.IsRunning ? ShieldTime.SecondsLeft(frame) : float.PositiveInfinity;

    // ---- Speed and place ----

    internal static bool SetSpeed(Bloon? boss, float multiplier, float seconds, long frame)
    {
        if (!IsThere(boss) || float.IsNaN(multiplier) || !(seconds > 0)) return false;
        Take(boss!);
        if (!SpeedTime.IsRunning) track = set = boss!.trackSpeedMultiplier;
        SpeedTime.Start(frame, seconds);
        speed = Math.Clamp(multiplier, 0, 100);
        Hasten(boss!);
        return true;
    }

    internal static bool ResetSpeed(Bloon? boss)
    {
        if (!IsOurs(boss) || !SpeedTime.IsRunning) return false;
        SpeedTime.Stop();
        Slacken(boss!);
        return true;
    }

    internal static float SpeedMultiplier(Bloon? boss) => IsOurs(boss) && SpeedTime.IsRunning ? speed : 1;

    internal static float Dash(Bloon? boss, float distance, float stopBefore)
    {
        if (!IsThere(boss) || boss!.path is not { } path || float.IsNaN(distance)) return 0;
        var from = boss.DistanceTraveled;
        var radius = boss.bloonModel.radius;
        // One that is nearer to the exit than it may go stays where it is: a dash ahead never moves it back
        var to = distance >= 0
            ? Math.Max(from, Math.Min(from + distance, BossTrack.ExitOf(path, radius) - Math.Max(0, stopBefore)))
            : Math.Min(from, Math.Max(from + distance, BossTrack.EntryOf(path, radius)));
        if (to == from) return 0;
        boss.SetPath(path, to, true);
        return to - from;
    }

    // ---- Not being hurt ----

    internal static bool MakeInvulnerable(Bloon? boss, float seconds, long frame)
    {
        if (!IsThere(boss) || !(seconds > 0)) return false;
        Take(boss!);
        if (!SafeTime.IsRunning) gameSafe = boss!.isInvunerable;
        if (!SafeTime.IsRunning || frame + BossTimer.Frames(seconds) > SafeTime.DueFrame) SafeTime.Start(frame, seconds);
        boss!.isInvunerable = true;
        return true;
    }

    internal static bool EndInvulnerable(Bloon? boss)
    {
        if (!IsOurs(boss) || !SafeTime.IsRunning) return false;
        SafeTime.Stop();
        // The game's own, at a skull, goes on for as long as it lasts
        boss!.isInvunerable = gameSafe;
        return true;
    }

    // ---- Not being hurt by a class of towers ----

    /// <summary>
    /// Keeps the class on. The game has room for one only: with two, neither counts (measured on 58.2, where it still shows
    /// IMMUNE). So the boss's takes the place of the game's own, and what the game sets meanwhile is kept for when it is over. That it sets
    /// the very same class can't be seen, and is then not put back.
    /// </summary>
    private static void Cover(Bloon boss)
    {
        var now = boss.TowerSetImmunity;
        if (now == immune) return;
        gameImmune = now;
        boss.ApplyTowerSetImmunity(immune);
    }

    /// <summary>The game's own is put back, which may be none</summary>
    private static void Bare(Bloon boss)
    {
        // What the game has set since the last frame is newer than what is kept
        if (boss.TowerSetImmunity == immune && immune != gameImmune) boss.ApplyTowerSetImmunity(gameImmune);
    }

    internal static bool MakeImmune(Bloon? boss, TowerSet towers, float seconds, long frame)
    {
        if (!IsThere(boss) || !BossHitters.IsOneClass(towers) || !(seconds > 0)) return false;
        Take(boss!);
        if (ImmuneTime.IsRunning) Bare(boss!);
        gameImmune = boss!.TowerSetImmunity;
        immune = towers;
        ImmuneTime.Start(frame, seconds);
        Cover(boss);
        return true;
    }

    internal static bool EndImmune(Bloon? boss)
    {
        if (!IsOurs(boss) || !ImmuneTime.IsRunning) return false;
        ImmuneTime.Stop();
        Bare(boss!);
        return true;
    }

    internal static TowerSet ImmuneTo(Bloon? boss) => boss is {IsDestroyed: false} ? boss.TowerSetImmunity : TowerSet.None;

    internal static float ImmuneSecondsLeft(Bloon? boss, long frame) => !IsOurs(boss) || !ImmuneTime.IsRunning ? 0 :
        ImmuneTime.DueFrame >= BossTimer.MaxFrames ? float.PositiveInfinity : ImmuneTime.SecondsLeft(frame);

    /// <summary>
    /// Runs <paramref name="make"/>, the round's save, without what lasts for a time: a reloaded round doesn't know when it is
    /// to end, so a boss saved with it would have it for good. The same rule as the towers' (#477).
    /// </summary>
    internal static T WithoutTimed<T>(Func<T> make)
    {
        if (held is not {IsDestroyed: false} boss) return make();
        var safe = SafeTime.IsRunning;
        var (amount, original) = ShieldTime.IsRunning && Layer(boss) is { } layer ? (layer.amount, layer.original) : (0, 0);
        var hastened = SpeedTime.IsRunning && boss.trackSpeedMultiplier == set;
        var covered = ImmuneTime.IsRunning;
        if (!safe && amount <= 0 && !hastened && !covered) return make();

        if (safe) boss.isInvunerable = gameSafe;
        if (amount > 0) Drop(boss);
        if (hastened) boss.trackSpeedMultiplier = track;
        if (covered) Bare(boss);
        try
        {
            return make();
        }
        finally
        {
            if (safe && SafeTime.IsRunning) boss.isInvunerable = true;
            if (amount > 0 && ShieldTime.IsRunning) PutBack(boss, amount, original);
            if (hastened) boss.trackSpeedMultiplier = set;
            if (covered && ImmuneTime.IsRunning) Cover(boss);
        }
    }

    private static void PutBack(Bloon boss, int amount, int original)
    {
        boss.AddArmourLayer(new BloonArmour {id = ShieldLayer, amount = 1000, original = 1000});
        if (Layer(boss) is not { } layer) return;
        layer.amount = amount;
        layer.original = original;
    }
}
