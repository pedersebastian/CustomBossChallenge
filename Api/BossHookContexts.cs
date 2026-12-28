using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Projectiles;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Track;

namespace CustomBossChallenge.Api;

// What a boss's hooks are given (#370). Each hook gets one object, not separate parameters, so a later version can add a
// field without changing the signature a compiled boss mod overrides. The objects are CBC's own and reused from call to
// call: read what is needed during the call, and don't keep them. What a match's hooks have in common is in BossContext; the
// "new" members here are those a boss mod built before it had names in these classes.

/// <summary>The game model of a match that has this boss in it, in <see cref="ModCustomBoss.ChangeMatchModel"/></summary>
public sealed class BossModelContext
{
    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>The match's own copy of the game model: towers, upgrades, rounds, bloons</summary>
    public GameModel GameModel { get; internal set; } = null!;

    /// <summary>
    /// The match's towers that pass <paramref name="where"/> (all when null), every upgrade of them, to change in
    /// <see cref="ModCustomBoss.ChangeMatchModel"/>. Since CBC 2.18.0.
    /// </summary>
    public System.Collections.Generic.List<TowerModel> Towers(System.Func<TowerModel, bool>? where = null) => BossTowerModels.Towers(GameModel, where);

    /// <summary>The projectiles of a tower, anywhere in its attacks and abilities, that do damage. Since CBC 2.18.0.</summary>
    public System.Collections.Generic.List<ProjectileModel> DamagingProjectiles(TowerModel tower) => BossTowerModels.DamagingProjectiles(tower);

    /// <summary>
    /// Makes the damage of the towers that pass <paramref name="where"/> count <paramref name="multiplier"/> times against bloons
    /// with <paramref name="tag"/> (a tag your boss's models carry), on every projectile of theirs that does damage. Start
    /// <paramref name="name"/> with your <see cref="ModCustomBoss.BossName"/>: a projectile that has a modifier of that name is
    /// left as it is, so calling it again is safe. Since CBC 2.18.0.
    /// </summary>
    /// <returns>How many projectiles were changed</returns>
    public int AddDamageModifierForTag(System.Func<TowerModel, bool>? where, string name, string tag, float multiplier) =>
        BossTowerModels.AddDamageModifierForTag(GameModel, where, name, tag, multiplier);

    /// <summary>Whether a tower has a damage modifier of this name, from <see cref="AddDamageModifierForTag"/>. Since CBC 2.18.0.</summary>
    public bool HasDamageModifier(TowerModel tower, string name) => BossTowerModels.HasDamageModifier(tower, name);

    /// <summary>The setup the match is played with</summary>
    public BossSetup Setup { get; internal set; } = null!;
}

/// <summary>The match a boss is in, at its start and end</summary>
public sealed class BossMatchContext : BossContext
{
    /// <summary>The boss the hook is for</summary>
    public new BossType Boss { get => base.Boss; internal set => base.Boss = value; }

    /// <summary>The match's boss manager, which is the game's one</summary>
    public new BossBloonManager? Manager { get => base.Manager; internal set => base.Manager = value; }

    /// <summary>The round the match is on, as the game shows it (1 for the first), or 0 when it can't be told. Since CBC 2.18.0.</summary>
    public new int Round => BossRounds.Current;

    /// <summary>
    /// Shows a short message at the top of the screen, such as "Boss X does Y": for <paramref name="seconds"/> (1 to 10),
    /// faded in and out, one at a time and the next after it. Give it the text in the player's language
    /// (<c>text.Localize()</c>): CBC shapes it so Arabic reads the right way, so don't pass it through <c>CbcText.Shape</c>
    /// first. The same text as the one shown or the last waiting is ignored, so calling it every frame shows it once. The
    /// seconds are real time while the game plays; a paused game does not use them up. Since CBC 2.18.0.
    /// </summary>
    public new void Announce(string text, float seconds = 3f) => Visuals.Announcer.Show(text, seconds);

    /// <summary>The match's simulation: towers, bloons, cash and lives. Since CBC 2.18.0.</summary>
    public new Simulation? Sim => Manager?.sim;

    /// <summary>
    /// The simulation frame, counted from the start of the match and the same count as <see cref="BossTickContext.Frame"/>:
    /// what a <see cref="BossTimer"/> needs in a hook that has no frame of its own. 0 when there is no simulation. Since CBC 2.18.0.
    /// </summary>
    public new long Frame => Sim is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>The boss on the map now, whichever boss it is; null between tiers. Since CBC 2.18.0.</summary>
    public new Bloon? CurrentBoss => Manager?.CurrentBoss;

    /// <summary>The setup the match is played with</summary>
    public new BossSetup Setup { get => base.Setup; internal set => base.Setup = value; }

    /// <summary>
    /// What <see cref="ModCustomBoss.SaveState"/> gave for the round a retry or a continued game starts from, in
    /// <see cref="ModCustomBoss.OnMatchStart"/>. Null in a new or restarted match, and when nothing was saved. It is text
    /// from a file, so it may come from another version of the boss mod: ignore what can't be read.
    /// </summary>
    public string? ResumedState { get; internal set; }

    /// <summary>
    /// What the boss does in this match and when: add to it in <see cref="ModCustomBoss.OnMatchStart"/>, see
    /// <see cref="BossAbilities"/>. Empty at the start of every match. Since CBC 2.19.0.
    /// </summary>
    public BossAbilities Abilities { get; } = new();

    /// <summary>
    /// The boss's seed for the match, the same in a retry and a continued game of it, and another for each boss of the match.
    /// Since CBC 2.18.0. Draw with <see cref="RandomAt"/>, not a <see cref="System.Random"/> of your own, to have a boss that
    /// behaves the same after a retry.
    /// </summary>
    public new int Seed { get => base.Seed; internal set => base.Seed = value; }

    /// <summary>
    /// A random generator for <paramref name="position"/> that is the same after a retry or a continued game, see
    /// <see cref="CbcApi.RandomAt"/>. Since CBC 2.18.0.
    /// </summary>
    public new System.Random RandomAt(long position, int stream = 0) => CbcApi.RandomAt(Seed, position, stream);
}

/// <summary>One simulation frame of a match that has this boss in it, whether or not it is the boss on the map now</summary>
public sealed class BossTickContext : BossContext
{
    /// <summary>The boss the hook is for</summary>
    public new BossType Boss { get => base.Boss; internal set => base.Boss = value; }

    /// <summary>The match's boss manager, which is the game's one</summary>
    public new BossBloonManager Manager { get => base.Manager!; internal set => base.Manager = value; }

    /// <summary>The round the match is on, as the game shows it (1 for the first), or 0 when it can't be told. Since CBC 2.18.0.</summary>
    public new int Round => BossRounds.Current;

    /// <summary>
    /// Shows a short message at the top of the screen, such as "Boss X does Y": for <paramref name="seconds"/> (1 to 10),
    /// faded in and out, one at a time and the next after it. Give it the text in the player's language
    /// (<c>text.Localize()</c>): CBC shapes it so Arabic reads the right way, so don't pass it through <c>CbcText.Shape</c>
    /// first. The same text as the one shown or the last waiting is ignored, so calling it every frame shows it once. The
    /// seconds are real time while the game plays; a paused game does not use them up. Since CBC 2.18.0.
    /// </summary>
    public new void Announce(string text, float seconds = 3f) => Visuals.Announcer.Show(text, seconds);

    /// <summary>
    /// Spawns <paramref name="count"/> (at most 100) of the boss's own bloons <paramref name="id"/> on the track, relative
    /// to <see cref="OwnBoss"/> (nothing is spawned when it isn't on the map): the first at <paramref name="offset"/> from it (negative behind it, nearer the start; positive ahead), each
    /// next one <paramref name="spacing"/> further on. Both are distances along the track, not frames like
    /// <c>SpawnBloons</c>, and the bloons are kept on the track. The id must be one of the boss's <c>OwnedBloonIds</c>: any
    /// other is refused and the log says so once. Returns how many were spawned. Since CBC 2.18.0.
    /// </summary>
    public new int SpawnOwned(string id, int count, float spacing, float offset = 0) =>
        BossSpawns.SpawnOwned(Manager, OwnBoss, id, count, spacing, offset);

    /// <summary>The match's simulation: towers, bloons, cash and lives. Since CBC 2.18.0.</summary>
    public new Simulation? Sim => Manager.sim;

    /// <summary>The setup the match is played with</summary>
    public new BossSetup Setup { get => base.Setup; internal set => base.Setup = value; }

    /// <summary>The simulation frame, counted from the start of the match</summary>
    public new long Frame { get; internal set; }

    /// <summary>The boss on the map now, whichever boss it is; null between tiers</summary>
    public new Bloon? CurrentBoss { get; internal set; }

    /// <summary>The boss on the map now if it is this one, otherwise null</summary>
    public new Bloon? OwnBoss { get => base.OwnBoss; internal set => base.OwnBoss = value; }

    /// <summary>
    /// How much further along the track <see cref="OwnBoss"/> can go before it leaks, or 0 without it. Not the same
    /// as the path's <c>Length</c>: on most maps a boss leaks before that. It walks on by itself too, so a boss that moves
    /// itself with <c>SetPath</c> should stop a little before. Since CBC 2.19.0.
    /// </summary>
    public new float DistanceToExit => BossTrack.DistanceToExit(OwnBoss);

    /// <summary>The tier of <see cref="OwnBoss"/>, or 0 without one</summary>
    public new int Tier { get => base.Tier; internal set => base.Tier = value; }

    /// <summary>Whether <see cref="OwnBoss"/> is an Elite tier; false without it</summary>
    public new bool Elite { get => base.Elite; internal set => base.Elite = value; }

    /// <summary>
    /// Whether the shield from <see cref="BossContext.AddShield(float)"/> was broken since the last frame: by hits, or by
    /// <see cref="BossContext.DrainShield"/>. Not one whose time ran out or that <see cref="BossContext.RemoveShield"/> took, and not
    /// when the boss was beaten in the same moment. Since CBC 2.19.0.
    /// </summary>
    public bool ShieldBroken => OwnBoss != null && BossBody.ShieldBroken;

    /// <summary>
    /// The highest tier beaten in the match, whichever boss it was, or 0. CBC keeps it right through a retry and a continued
    /// game, which a boss counting its own defeats would not: a boss that was on the map and is gone was beaten when this
    /// has reached its tier.
    /// </summary>
    public new int HighestDefeatedTier { get; internal set; }

    /// <summary>Whether the match is played in CHIMPS</summary>
    public new bool IsChimps { get; internal set; }

    /// <summary>
    /// The health <see cref="OwnBoss"/> had at the last frame, or -1 when this boss wasn't on the map then. There is no
    /// damage hook (a Harmony patch on the game's damage crashes it), so a hit is what <see cref="OwnBoss"/>'s health
    /// lost since this: <see cref="HealthLost"/>.
    /// </summary>
    public float HealthLastFrame { get; internal set; }

    /// <summary>
    /// The boss's seed for the match, the same in a retry and a continued game of it, and another for each boss of the match.
    /// Since CBC 2.18.0. Draw with <see cref="RandomAt"/>, not a <see cref="System.Random"/> of your own, to have a boss that
    /// behaves the same after a retry.
    /// </summary>
    public new int Seed { get => base.Seed; internal set => base.Seed = value; }

    /// <summary>
    /// A random generator for <paramref name="position"/> that is the same after a retry or a continued game, see
    /// <see cref="CbcApi.RandomAt"/>. Since CBC 2.18.0.
    /// </summary>
    public new System.Random RandomAt(long position, int stream = 0) => CbcApi.RandomAt(Seed, position, stream);

    // Overloads, not an optional parameter: that would change the signature compiled boss mods call (#513)

    /// <summary>
    /// The towers within <paramref name="radius"/> of a bloon, such as the boss, in the map's own units. Also the towers that
    /// other towers make, such as an Engineer's sentries, wherever the tower that made them is. Since CBC 2.18.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(Bloon center, float radius) => TowersNear(center, radius, true);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a bloon, such as the boss, in the map's own units, with or without the
    /// towers that other towers make, such as an Engineer's sentries. Since CBC 2.19.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(Bloon center, float radius, bool includeSubTowers) => TowersNear(center.Position.X, center.Position.Y, radius, includeSubTowers);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a point on the map. Also the towers that other towers make, such as an
    /// Engineer's sentries, wherever the tower that made them is. Since CBC 2.18.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(float x, float y, float radius) => TowersNear(x, y, radius, true);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a point on the map, with or without the towers that other towers make,
    /// such as an Engineer's sentries. Since CBC 2.19.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(float x, float y, float radius, bool includeSubTowers) => base.TowersNear(x, y, radius, includeSubTowers);

    /// <summary>
    /// Stops the tower attacking for <paramref name="seconds"/>, counted in simulation frames like <see cref="BossTimer"/>.
    /// CBC puts it back when the time is up, and when the match ends. Freezing a frozen tower makes it last until the
    /// later time; endless seconds (<c>float.PositiveInfinity</c>) last until the match ends.
    /// A freeze still on when a round ends does not carry over Retry Last Round or Continue: the round is saved
    /// without it, so apply it again from a hook. Since CBC 2.18.0.
    /// </summary>
    /// <returns>Whether the tower was not frozen before and is now</returns>
    public new bool Freeze(Tower tower, float seconds) => base.Freeze(tower, seconds);

    /// <summary>The tower can't be sold for <paramref name="seconds"/>; the same rules as <see cref="Freeze"/>. Since CBC 2.18.0.</summary>
    /// <returns>Whether the tower could be sold before and can't now</returns>
    public new bool LockSelling(Tower tower, float seconds) => base.LockSelling(tower, seconds);

    /// <summary>
    /// Ends this boss's freeze of the tower now: it attacks again from this frame. A tower that another boss of the match
    /// has frozen too stays frozen until that one's time is up. Since CBC 2.19.0.
    /// </summary>
    /// <returns>Whether the tower was frozen and isn't now</returns>
    public new bool Unfreeze(Tower tower) => base.Unfreeze(tower);

    /// <summary>Ends this boss's lock on selling the tower now; the same rules as <see cref="Unfreeze"/>. Since CBC 2.19.0.</summary>
    /// <returns>Whether the tower couldn't be sold and can now</returns>
    public new bool UnlockSelling(Tower tower) => base.UnlockSelling(tower);

    /// <summary>
    /// Ends every freeze and lock on selling that this boss has on towers, such as when it is beaten. What another boss of
    /// the match has put on stays. Since CBC 2.19.0.
    /// </summary>
    public new void ReleaseTowers() => base.ReleaseTowers();

    /// <summary>Whether the tower is frozen by a boss now</summary>
    public new bool IsFrozen(Tower tower) => base.IsFrozen(tower);

    /// <summary>Whether a boss has locked the selling of the tower now</summary>
    public new bool IsSellingLocked(Tower tower) => base.IsSellingLocked(tower);

    /// <summary>How much health <see cref="OwnBoss"/> lost since the last frame, 0 when none or it has just arrived</summary>
    public float HealthLost => OwnBoss != null && HealthLastFrame >= 0 ? System.Math.Max(0, HealthLastFrame - OwnBoss.health) : 0;

    internal HitHistory Hits { get; } = new();

    /// <summary>The most health <see cref="OwnBoss"/> can have, or 0 without it. Since CBC 2.18.0.</summary>
    public new float MaxHealth => OwnBoss?.bloonModel?.maxHealth ?? 0;

    /// <summary><see cref="OwnBoss"/>'s health as a share of its most, from 0 to 1, or 0 without it. Since CBC 2.18.0.</summary>
    public new float HealthShare => MaxHealth > 0 ? (float) OwnBoss!.health / MaxHealth : 0;

    /// <summary>What <see cref="HealthLost"/> is of the most health, like 0.05 for a hit of a twentieth. Since CBC 2.18.0.</summary>
    public float HealthLostShare => MaxHealth > 0 ? HealthLost / MaxHealth : 0;

    /// <summary>
    /// The health <see cref="OwnBoss"/> lost in the last <paramref name="seconds"/> (at most 60), also this frame. CBC adds
    /// it up from the health each frame, which is how a damage hook would have been used. Forgotten when the boss leaves the
    /// map and after a retry. Since CBC 2.18.0.
    /// </summary>
    public float DamageInLast(float seconds) => Hits.Sum(Frame, seconds);

    /// <summary>The same as a share of <see cref="MaxHealth"/>. Since CBC 2.18.0.</summary>
    public float DamageShareInLast(float seconds) => MaxHealth > 0 ? DamageInLast(seconds) / MaxHealth : 0;

    /// <summary>
    /// The most health the boss lost in one frame in the last <paramref name="seconds"/> (at most 60): the biggest hit,
    /// which a boss that reacts to a big hit looks at. Since CBC 2.18.0.
    /// </summary>
    public float BiggestHitInLast(float seconds) => Hits.Biggest(Frame, seconds);
}

/// <summary>A tier of the boss: it spawned, was beaten, or leaked with health left</summary>
public sealed class BossTierContext : BossContext
{
    /// <summary>The boss the hook is for</summary>
    public new BossType Boss { get => base.Boss; internal set => base.Boss = value; }

    /// <summary>The match's boss manager, which is the game's one</summary>
    public new BossBloonManager? Manager { get => base.Manager; internal set => base.Manager = value; }

    /// <summary>The round the match is on, as the game shows it (1 for the first), or 0 when it can't be told. Since CBC 2.18.0.</summary>
    public new int Round => BossRounds.Current;

    /// <summary>
    /// Shows a short message at the top of the screen, such as "Boss X does Y": for <paramref name="seconds"/> (1 to 10),
    /// faded in and out, one at a time and the next after it. Give it the text in the player's language
    /// (<c>text.Localize()</c>): CBC shapes it so Arabic reads the right way, so don't pass it through <c>CbcText.Shape</c>
    /// first. The same text as the one shown or the last waiting is ignored, so calling it every frame shows it once. The
    /// seconds are real time while the game plays; a paused game does not use them up. Since CBC 2.18.0.
    /// </summary>
    public new void Announce(string text, float seconds = 3f) => Visuals.Announcer.Show(text, seconds);

    /// <summary>
    /// Spawns <paramref name="count"/> (at most 100) of the boss's own bloons <paramref name="id"/> on the track, relative
    /// to the boss tier: the first at <paramref name="offset"/> from it (negative behind it, nearer the start; positive ahead), each
    /// next one <paramref name="spacing"/> further on. Both are distances along the track, not frames like
    /// <c>SpawnBloons</c>, and the bloons are kept on the track. The id must be one of the boss's <c>OwnedBloonIds</c>: any
    /// other is refused and the log says so once. Returns how many were spawned. Since CBC 2.18.0.
    /// </summary>
    public new int SpawnOwned(string id, int count, float spacing, float offset = 0) =>
        BossSpawns.SpawnOwned(Manager, Bloon, id, count, spacing, offset);

    /// <summary>
    /// Ends this boss's freeze of the tower now: it attacks again from this frame. A tower that another boss of the match
    /// has frozen too stays frozen until that one's time is up. Since CBC 2.19.0.
    /// </summary>
    /// <returns>Whether the tower was frozen and isn't now</returns>
    public new bool Unfreeze(Tower tower) => base.Unfreeze(tower);

    /// <summary>Ends this boss's lock on selling the tower now; the same rules as <see cref="Unfreeze"/>. Since CBC 2.19.0.</summary>
    /// <returns>Whether the tower couldn't be sold and can now</returns>
    public new bool UnlockSelling(Tower tower) => base.UnlockSelling(tower);

    /// <summary>
    /// Ends every freeze and lock on selling that this boss has on towers, such as when it is beaten. What another boss of
    /// the match has put on stays. Since CBC 2.19.0.
    /// </summary>
    public new void ReleaseTowers() => base.ReleaseTowers();

    /// <summary>The match's simulation: towers, bloons, cash and lives. Since CBC 2.18.0.</summary>
    public new Simulation? Sim => Manager?.sim;

    /// <summary>
    /// The simulation frame, counted from the start of the match and the same count as <see cref="BossTickContext.Frame"/>:
    /// what a <see cref="BossTimer"/> needs in a hook that has no frame of its own. 0 when there is no simulation. Since CBC 2.18.0.
    /// </summary>
    public new long Frame => Sim is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>The boss on the map now, whichever boss it is; null between tiers. Since CBC 2.18.0.</summary>
    public new Bloon? CurrentBoss => Manager?.CurrentBoss;

    /// <summary>The setup the match is played with</summary>
    public new BossSetup Setup { get => base.Setup; internal set => base.Setup = value; }

    /// <summary>The tier, counted from 1; tiers above 5 are stronger copies of tier 5</summary>
    public new int Tier { get => base.Tier; internal set => base.Tier = value; }

    /// <summary>Whether the tier is the Elite boss</summary>
    public new bool Elite { get => base.Elite; internal set => base.Elite = value; }

    /// <summary>
    /// The boss tier the hook is about. While <c>OnTierDefeated</c> and <c>OnLeak</c> run, its display is still where it was last
    /// seen on the map, for an effect there; right after, the game takes the display away.
    /// </summary>
    public Bloon Bloon { get => OwnBoss!; internal set => OwnBoss = value; }

    /// <summary>The boss's seed for the match, see <see cref="BossMatchContext.Seed"/>. Since CBC 2.18.0.</summary>
    public new int Seed { get => base.Seed; internal set => base.Seed = value; }

    /// <summary>A random generator that is the same after a retry, see <see cref="CbcApi.RandomAt"/>. Since CBC 2.18.0.</summary>
    public new System.Random RandomAt(long position, int stream = 0) => CbcApi.RandomAt(Seed, position, stream);
}

/// <summary>
/// A boss's health went past one of its skulls (<see cref="ModCustomBoss.OnSkull"/>). Since CBC 2.18.0.
/// </summary>
public sealed class BossSkullContext : BossContext
{
    /// <summary>The boss the hook is for</summary>
    public new BossType Boss { get => base.Boss; internal set => base.Boss = value; }

    /// <summary>The match's boss manager, which is the game's one</summary>
    public new BossBloonManager Manager { get => base.Manager!; internal set => base.Manager = value; }

    /// <summary>The round the match is on, as the game shows it (1 for the first), or 0 when it can't be told. Since CBC 2.18.0.</summary>
    public new int Round => BossRounds.Current;

    /// <summary>
    /// Shows a short message at the top of the screen, such as "Boss X does Y": for <paramref name="seconds"/> (1 to 10),
    /// faded in and out, one at a time and the next after it. Give it the text in the player's language
    /// (<c>text.Localize()</c>): CBC shapes it so Arabic reads the right way, so don't pass it through <c>CbcText.Shape</c>
    /// first. The same text as the one shown or the last waiting is ignored, so calling it every frame shows it once. The
    /// seconds are real time while the game plays; a paused game does not use them up. Since CBC 2.18.0.
    /// </summary>
    public new void Announce(string text, float seconds = 3f) => Visuals.Announcer.Show(text, seconds);

    /// <summary>
    /// Spawns <paramref name="count"/> (at most 100) of the boss's own bloons <paramref name="id"/> on the track, relative
    /// to the boss tier: the first at <paramref name="offset"/> from it (negative behind it, nearer the start; positive ahead), each
    /// next one <paramref name="spacing"/> further on. Both are distances along the track, not frames like
    /// <c>SpawnBloons</c>, and the bloons are kept on the track. The id must be one of the boss's <c>OwnedBloonIds</c>: any
    /// other is refused and the log says so once. Returns how many were spawned. Since CBC 2.18.0.
    /// </summary>
    public new int SpawnOwned(string id, int count, float spacing, float offset = 0) =>
        BossSpawns.SpawnOwned(Manager, Bloon, id, count, spacing, offset);

    /// <summary>The match's simulation: towers, bloons, cash and lives. Since CBC 2.18.0.</summary>
    public new Simulation? Sim => Manager.sim;

    /// <summary>
    /// The simulation frame, counted from the start of the match and the same count as <see cref="BossTickContext.Frame"/>:
    /// what a <see cref="BossTimer"/> needs in a hook that has no frame of its own. 0 when there is no simulation. Since CBC 2.18.0.
    /// </summary>
    public new long Frame => Sim is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>The setup the match is played with</summary>
    public new BossSetup Setup { get => base.Setup; internal set => base.Setup = value; }

    /// <summary>The boss's seed for the match, see <see cref="BossMatchContext.Seed"/></summary>
    public new int Seed { get => base.Seed; internal set => base.Seed = value; }

    /// <summary>A random generator that is the same after a retry, see <see cref="CbcApi.RandomAt"/></summary>
    public new System.Random RandomAt(long position, int stream = 0) => CbcApi.RandomAt(Seed, position, stream);

    /// <summary>The tier of the boss that is on the map, from 1</summary>
    public new int Tier { get => base.Tier; internal set => base.Tier = value; }

    /// <summary>Whether it is an Elite tier</summary>
    public new bool Elite { get => base.Elite; internal set => base.Elite = value; }

    /// <summary>The boss on the map</summary>
    public Bloon Bloon { get => OwnBoss!; internal set => OwnBoss = value; }

    /// <summary>
    /// How much further along the track the boss can go before it leaks. Not the same as the path's
    /// <c>Length</c>: on most maps a boss leaks before that. It walks on by itself too, so a boss that moves itself with
    /// <c>SetPath</c> should stop a little before. Since CBC 2.19.0.
    /// </summary>
    public new float DistanceToExit => BossTrack.DistanceToExit(Bloon);

    /// <summary>
    /// The skull it went past, counted from 1 in the order the skulls come: the first is the one at the highest health share
    /// </summary>
    public int Skull { get; internal set; }

    /// <summary>How many skulls this tier has, as the setup has set them</summary>
    public int Skulls { get; internal set; }

    /// <summary>The skull's place on the health bar as a share of the boss's health, like 0.75</summary>
    public float Threshold { get; internal set; }

    /// <summary>Whether it is the last skull, the one with the least health</summary>
    public bool IsLast => Skull == Skulls;

    // Overloads, not an optional parameter: that would change the signature compiled boss mods call (#513)

    /// <summary>
    /// The towers within <paramref name="radius"/> of a bloon, such as the boss, in the map's own units. Also the towers that
    /// other towers make, such as an Engineer's sentries, wherever the tower that made them is. Since CBC 2.18.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(Bloon center, float radius) => TowersNear(center, radius, true);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a bloon, such as the boss, in the map's own units, with or without the
    /// towers that other towers make, such as an Engineer's sentries. Since CBC 2.19.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(Bloon center, float radius, bool includeSubTowers) => TowersNear(center.Position.X, center.Position.Y, radius, includeSubTowers);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a point on the map. Also the towers that other towers make, such as an
    /// Engineer's sentries, wherever the tower that made them is. Since CBC 2.18.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(float x, float y, float radius) => TowersNear(x, y, radius, true);

    /// <summary>
    /// The towers within <paramref name="radius"/> of a point on the map, with or without the towers that other towers make,
    /// such as an Engineer's sentries. Since CBC 2.19.0.
    /// </summary>
    public new System.Collections.Generic.List<Tower> TowersNear(float x, float y, float radius, bool includeSubTowers) => base.TowersNear(x, y, radius, includeSubTowers);

    /// <summary>
    /// Stops the tower attacking for <paramref name="seconds"/>, counted in simulation frames like <see cref="BossTimer"/>.
    /// CBC puts it back when the time is up, and when the match ends. Freezing a frozen tower makes it last until the
    /// later time; endless seconds (<c>float.PositiveInfinity</c>) last until the match ends.
    /// A freeze still on when a round ends does not carry over Retry Last Round or Continue: the round is saved
    /// without it, so apply it again from a hook. Since CBC 2.18.0.
    /// </summary>
    /// <returns>Whether the tower was not frozen before and is now</returns>
    public new bool Freeze(Tower tower, float seconds) => base.Freeze(tower, seconds);

    /// <summary>The tower can't be sold for <paramref name="seconds"/>; the same rules as <see cref="Freeze"/>. Since CBC 2.18.0.</summary>
    /// <returns>Whether the tower could be sold before and can't now</returns>
    public new bool LockSelling(Tower tower, float seconds) => base.LockSelling(tower, seconds);

    /// <summary>
    /// Ends this boss's freeze of the tower now: it attacks again from this frame. A tower that another boss of the match
    /// has frozen too stays frozen until that one's time is up. Since CBC 2.19.0.
    /// </summary>
    /// <returns>Whether the tower was frozen and isn't now</returns>
    public new bool Unfreeze(Tower tower) => base.Unfreeze(tower);

    /// <summary>Ends this boss's lock on selling the tower now; the same rules as <see cref="Unfreeze"/>. Since CBC 2.19.0.</summary>
    /// <returns>Whether the tower couldn't be sold and can now</returns>
    public new bool UnlockSelling(Tower tower) => base.UnlockSelling(tower);

    /// <summary>
    /// Ends every freeze and lock on selling that this boss has on towers, such as when it is beaten. What another boss of
    /// the match has put on stays. Since CBC 2.19.0.
    /// </summary>
    public new void ReleaseTowers() => base.ReleaseTowers();

    /// <summary>Whether the tower is frozen by a boss now</summary>
    public new bool IsFrozen(Tower tower) => base.IsFrozen(tower);

    /// <summary>Whether a boss has locked the selling of the tower now</summary>
    public new bool IsSellingLocked(Tower tower) => base.IsSellingLocked(tower);
}

/// <summary>A bloon the boss owns (<see cref="ModCustomBoss.OwnedBloonIds"/>) that leaked or was popped</summary>
public sealed class OwnedBloonContext : BossContext
{
    /// <summary>The boss the hook is for</summary>
    public new BossType Boss { get => base.Boss; internal set => base.Boss = value; }

    /// <summary>The match's boss manager, which is the game's one. Since CBC 2.18.0.</summary>
    public new BossBloonManager? Manager { get => base.Manager; internal set => base.Manager = value; }

    /// <summary>The match's simulation: towers, bloons, cash and lives. Since CBC 2.18.0.</summary>
    public new Simulation? Sim => Manager?.sim;

    /// <summary>
    /// The simulation frame, counted from the start of the match and the same count as <see cref="BossTickContext.Frame"/>:
    /// what a <see cref="BossTimer"/> needs in a hook that has no frame of its own. 0 when there is no simulation. Since CBC 2.18.0.
    /// </summary>
    public new long Frame => Sim is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>The boss on the map now, whichever boss it is; null between tiers. Since CBC 2.18.0.</summary>
    public new Bloon? CurrentBoss => Manager?.CurrentBoss;

    /// <summary>The setup the match is played with</summary>
    public new BossSetup Setup { get => base.Setup; internal set => base.Setup = value; }

    /// <summary>
    /// The bloon. One that leaked is still on the map, and <c>Bloon.bloonModel.id</c> is one of
    /// <see cref="ModCustomBoss.OwnedBloonIds"/>; one that was popped is gone, or is the bloon that was inside it, so ask
    /// <see cref="Id"/> and <see cref="Position"/> then.
    /// </summary>
    public Bloon Bloon { get; internal set; } = null!;

    /// <summary>Which of <see cref="ModCustomBoss.OwnedBloonIds"/> it is, or was. Since CBC 2.19.0.</summary>
    public string Id { get; internal set; } = "";

    /// <summary>
    /// Where it was, as the map counts: the centre is 0, 0. With <see cref="BossContext.TowersNear(float, float, float)"/> a
    /// bloon that is popped can do something to the towers around it. Since CBC 2.19.0.
    /// </summary>
    public UnityEngine.Vector2 Position { get; internal set; }
}

/// <summary>
/// An extra tier of the boss, tier 6 to 10, that CBC has made from the boss's tier 5, in
/// <see cref="ModCustomBoss.ChangeExtraTier"/>. Since CBC 2.18.0.
/// </summary>
public sealed class BossExtraTierContext
{
    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>Whether it is the boss's Elite tier</summary>
    public bool Elite { get; internal set; }

    /// <summary>The tier, 6 to 10</summary>
    public int Tier { get; internal set; }

    /// <summary>How many tiers above 5 it is: 1 for tier 6, 5 for tier 10</summary>
    public int StepsAbove5 => Tier - CbcApi.Tiers;

    /// <summary>
    /// The model of the extra tier, a copy of tier 5's with its health and speed set, and the abilities of the game's own
    /// bosses made stronger unless <see cref="ModCustomBoss.AmplifiesExtraTiers"/> says no. Change it: it is the one the
    /// match plays. It is new for each match, so what the hook does to it is never done twice.
    /// </summary>
    public BloonModel Model { get; internal set; } = null!;

    /// <summary>The boss's tier 5 model, the one <see cref="Model"/> was made from. Read it, never change it: it is shared.</summary>
    public BloonModel Tier5 { get; internal set; } = null!;
}
