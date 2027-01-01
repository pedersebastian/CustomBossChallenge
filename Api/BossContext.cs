using System.Collections.Generic;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.TowerSets;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>
/// What every hook of a match is given, and what a boss can do from any of them: to itself, to the towers, to its own bloons
/// and to the player's cash. <see cref="BossMatchContext"/>, <see cref="BossTickContext"/>, <see cref="BossTierContext"/>,
/// <see cref="BossSkullContext"/> and <see cref="OwnedBloonContext"/> are all one, so an attack written once as
/// <c>void Attack(BossContext context)</c> can be called from <c>OnSkull</c>, <c>OnTick</c> and the rest. Since CBC 2.19.0:
/// a boss that uses it sets <see cref="ModCustomBoss.MinCbcVersion"/>.
/// <para>
/// CBC's own object, used again from call to call: read what is needed during the call, and don't keep it.
/// </para>
/// </summary>
// The contexts had most of these members before they had this in common (2.18.0). They keep them, as "new" members that come
// here: a compiled boss mod names the class a member is in, and one that sets MinCbcVersion 2.18.0 must run on that CBC too.
// What is new since goes here only.
public abstract class BossContext
{
    private protected BossContext()
    {
    }

    /// <summary>The boss the hook is for</summary>
    public BossType Boss { get; internal set; }

    /// <summary>The match's boss manager, which is the game's one</summary>
    public BossBloonManager? Manager { get; internal set; }

    /// <summary>The match's simulation: towers, bloons, cash and lives</summary>
    public Simulation? Sim => Manager?.sim;

    /// <summary>The setup the match is played with</summary>
    public BossSetup Setup { get; internal set; } = null!;

    /// <summary>
    /// The simulation frame, counted from the start of the match: what a <see cref="BossTimer"/> needs. 0 without a simulation.
    /// </summary>
    public long Frame => Sim is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>The round the match is on, as the game shows it (1 for the first), or 0 when it can't be told</summary>
    public int Round => BossRounds.Current;

    /// <summary>The boss's seed for the match, see <see cref="BossMatchContext.Seed"/></summary>
    public int Seed { get; internal set; }

    /// <summary>A random generator that is the same after a retry, see <see cref="CbcApi.RandomAt"/></summary>
    public System.Random RandomAt(long position, int stream = 0) => CbcApi.RandomAt(Seed, position, stream);

    /// <summary>The boss on the map now, whichever boss it is; null between tiers</summary>
    public Bloon? CurrentBoss => Manager?.CurrentBoss;

    /// <summary>
    /// The tier of this boss that the hook is about, or the one on the map in a hook that isn't about one; null when this boss
    /// has none on the map
    /// </summary>
    public Bloon? OwnBoss { get; internal set; }

    /// <summary>The tier of <see cref="OwnBoss"/>, counted from 1, or 0 without one</summary>
    public int Tier { get; internal set; }

    /// <summary>Whether <see cref="OwnBoss"/> is an Elite tier; false without it</summary>
    public bool Elite { get; internal set; }

    /// <summary>Whether the match is played in CHIMPS, where a boss leaves the player's cash alone if it is to be fair</summary>
    public bool IsChimps => InGameData.CurrentGame?.selectedMode == BossOptions.ChimpsMode;

    /// <summary>
    /// The match's Boss Health setting, 1 for 100 %. It is in <see cref="MaxHealth"/> already; a number of your own that is to
    /// count the same in every match, such as so much shield for a dollar, is multiplied by it.
    /// </summary>
    public float BossHealthSetting => InGameData.CurrentGame?.dcModel?.bloonModifiers?.healthMultipliers?.boss ?? 1;

    /// <summary>The match's Boss Speed setting, 1 for 100 %</summary>
    public float BossSpeedSetting => InGameData.CurrentGame?.dcModel?.bloonModifiers?.bossSpeedMultiplier ?? 1;

    /// <summary>The highest tier beaten in the match, whichever boss it was, or 0; right also after a retry</summary>
    public int HighestDefeatedTier => CustomBossState.HighestDefeatedTier;

    /// <summary>
    /// Shows a short message at the top of the screen, see <see cref="BossTickContext.Announce"/>. Give it the text in the
    /// player's language (<c>text.Localize()</c>).
    /// </summary>
    public void Announce(string text, float seconds = 3f) => Visuals.Announcer.Show(text, seconds);

    /// <summary>
    /// Shows a short text on the map for about a second, rising from a point: "Frozen!", "-$500". It is the game's own effect for
    /// critical hits and cash. Give it the text in the player's language (<c>text.Localize()</c>).
    /// </summary>
    /// <returns>Whether it is shown</returns>
    public bool ShowText(string text, float x, float y, MapTextLook look = MapTextLook.Orange) => BossMapText.Show(Sim, text, x, y, look);

    /// <summary>The same, over a tower</summary>
    public bool ShowText(string text, Tower tower, MapTextLook look = MapTextLook.Orange) =>
        tower is {IsDestroyed: false} && ShowText(text, tower.Position.X, tower.Position.Y, look);

    /// <summary>The same, over a bloon or the boss</summary>
    public bool ShowText(string text, Bloon bloon, MapTextLook look = MapTextLook.Orange) =>
        bloon is {IsDestroyed: false} && ShowText(text, bloon.Position.X, bloon.Position.Y, look);

    /// <summary>
    /// Plays one of the game's own sounds, at the volume the player has set: <c>PlaySound("IceMonkey", "Freeze")</c>. More than two of
    /// one name are not played at once.
    /// </summary>
    /// <param name="from">The tower or bloon that makes it in the game, by its id: "IceMonkey-Paragon", "Lych3"</param>
    /// <param name="name">How the sound's name begins; one of those that fit is picked each time, and of all of them for "". "boss sounds IceMonkey" in Mod
    /// Helper's console lists the names.</param>
    /// <param name="volume">0 to 1</param>
    /// <returns>Whether there is such a sound</returns>
    public bool PlaySound(string from, string name, float volume = 1) => BossSounds.Play(from, name, volume);

    /// <summary>The same with a sound of your mod's own, as Mod Helper's <c>GetAudioClipReference</c> gives it for a file in the mod</summary>
    public bool PlaySound(Il2CppNinjaKiwi.Common.ResourceUtils.AudioClipReference clip, float volume = 1) =>
        BossSounds.Play(clip, clip is null ? "" : clip.AssetGUID, volume);

    /// <summary>
    /// Changes the music while the boss is on the map, for one that gets angry: the name of a sound file in your mod, as in
    /// <see cref="ModCustomBoss.Music"/>, or null for what it came with. The next tier comes with its own again.
    /// </summary>
    /// <returns>Whether it plays: the boss's music is on, and the mod has the file</returns>
    public bool ChangeMusic(string? track) => Visuals.BossMusic.Change(Boss, track);

    /// <summary>
    /// Shows one of the game's own effects on the map, such as an explosion: <c>ShowEffect("BombShooter", "Contact", x, y)</c>. It is only
    /// to look at, and goes by itself. A player who has turned effects down or off in the game's settings sees it smaller or not at
    /// all, so it never says something on its own that the player must know.
    /// </summary>
    /// <param name="from">The tower or bloon that makes it in the game, by its id: "MortarMonkey-500", "Bfb"</param>
    /// <param name="name">How the effect's name begins; one of those that fit is picked each time, and of all of them for "". "boss effects
    /// MortarMonkey-500" in Mod Helper's console lists the names.</param>
    /// <param name="x">Where on the map, as <see cref="TowersNear(float, float, float)"/> takes it</param>
    /// <param name="y">Where on the map</param>
    /// <param name="scale">How big: 2 for twice what the game makes it</param>
    /// <returns>Whether there is such an effect</returns>
    public bool ShowEffect(string from, string name, float x, float y, float scale = 1) => BossEffects.Show(Sim, from, name, x, y, scale);

    /// <summary>The same where a tower stands</summary>
    public bool ShowEffect(string from, string name, Tower tower, float scale = 1) =>
        tower is {IsDestroyed: false} && ShowEffect(from, name, tower.Position.X, tower.Position.Y, scale);

    /// <summary>The same where a bloon or the boss is now; it doesn't follow it</summary>
    public bool ShowEffect(string from, string name, Bloon bloon, float scale = 1) =>
        bloon is {IsDestroyed: false} && ShowEffect(from, name, bloon.Position.X, bloon.Position.Y, scale);

    /// <summary>
    /// Plays an animation of the boss's <see cref="ModCustomBoss.BodyModel"/> once, over the one that goes round and in place of one that
    /// plays. Parts it doesn't move go on as they were.
    /// </summary>
    /// <param name="animation">Its name in the file, whatever the case</param>
    /// <returns>Whether it plays: the boss is on the map, has a model, and the model has it</returns>
    public bool PlayAnimation(string animation) => Visuals.BodyModels.Play(OwnBoss, animation);

    /// <summary>Changes the animation of the boss's model that goes round and round, <c>Idle</c> at first; null for none</summary>
    /// <returns>Whether the model has it</returns>
    public bool LoopAnimation(string? animation) => Visuals.BodyModels.Loop(OwnBoss, animation);

    /// <summary>
    /// Shows or hides a part of the boss's model, with all that hangs on it: a shield that breaks, a crown for the later tiers. The next
    /// tier has all of its parts again.
    /// </summary>
    /// <returns>Whether the model has the part</returns>
    public bool ShowBodyPart(string part, bool shown) => Visuals.BodyModels.Show(OwnBoss, part, shown);

    /// <summary>
    /// Lets a colour come in from the edges of the screen for <paramref name="seconds"/>, behind the buttons and the numbers: something
    /// big is about to happen. How strong it is, is the colour's alpha. It takes a moment to come and to go, one takes over from the last, and
    /// it goes with the boss. <see cref="float.PositiveInfinity"/> keeps it until <see cref="EndGlow"/>.
    /// </summary>
    public bool GlowScreen(UnityEngine.Color color, float seconds) => Visuals.ScreenGlow.Show(Boss, OwnBoss, color, seconds, Frame);

    /// <summary>Lets the boss's <see cref="GlowScreen"/> fade away now</summary>
    /// <returns>Whether it was on</returns>
    public bool EndGlow() => Visuals.ScreenGlow.End(Boss);

    /// <summary>
    /// Draws a ring on the map to warn of an attack: its edge at <paramref name="radius"/>, as <see cref="TowersNear(float, float, float)"/>
    /// measures it, and a disc in it that has grown to the edge when <paramref name="seconds"/> are over. Do the attack then, with a
    /// <see cref="BossTimer"/>. It only shows: it goes when its time is up, when the boss is beaten, leaks or the match ends, and isn't
    /// saved. With <see cref="float.PositiveInfinity"/> it has no disc and stays until <see cref="HideRings"/>.
    /// </summary>
    /// <returns>Whether it is shown: not without a width or a time, and not more than 64 at once</returns>
    public bool ShowRing(float x, float y, float radius, float seconds, UnityEngine.Color color) =>
        Visuals.BossMapRings.Add(Boss, OwnBoss, null, null, x, y, radius, seconds, Frame, color);

    /// <summary>The same round a tower, a little wider than its foot. It goes when the tower is sold.</summary>
    public bool ShowRing(Tower tower, float seconds, UnityEngine.Color color) => tower is {IsDestroyed: false} &&
        Visuals.BossMapRings.Add(Boss, OwnBoss, tower, null, 0, 0, tower.towerModel.radius + 6, seconds, Frame, color);

    /// <summary>The same round a bloon or the boss, which it follows: how far an attack of the boss will reach</summary>
    public bool ShowRing(Bloon bloon, float radius, float seconds, UnityEngine.Color color) => bloon is {IsDestroyed: false} &&
        Visuals.BossMapRings.Add(Boss, OwnBoss, null, bloon, 0, 0, radius, seconds, Frame, color);

    /// <summary>Takes away all the rings the boss shows</summary>
    /// <returns>How many it was</returns>
    public int HideRings() => Visuals.BossMapRings.Hide(Boss);

    /// <summary>
    /// Shows that the boss has done something to a tower, and for how long: an icon over it with a ring that runs out, and the tower in the
    /// same colour. It does nothing to the tower: <c>if (context.Freeze(tower, 3)) context.MarkTower(tower, icon, 3, Color.cyan);</c> A new
    /// call for a tower takes the place of the one before. It goes with the time, the tower and the boss; <see cref="ReleaseTowers"/> takes
    /// all of them away as well.
    /// </summary>
    /// <param name="icon">The id of a picture, as for <see cref="BossPanel.Icon"/>: one of <c>VanillaSprites</c>, or your mod's own. "" for only
    /// the ring.</param>
    /// <param name="seconds">In simulation time; <c>float.PositiveInfinity</c> for a ring that stays whole</param>
    /// <returns>Whether it is marked</returns>
    public bool MarkTower(Tower tower, string icon, float seconds, UnityEngine.Color color) =>
        Visuals.TowerMarks.Put(Boss, OwnBoss, tower, icon ?? "", seconds, Frame, color);

    /// <summary>Takes the boss's mark off a tower</summary>
    /// <returns>Whether it had one</returns>
    public bool UnmarkTower(Tower tower) => Visuals.TowerMarks.Remove(Boss, tower);

    /// <summary>
    /// Does something in <paramref name="seconds"/>, counted in simulation frames like a <see cref="BossTimer"/>: an attack after its
    /// warning, or the end of one. Asked for while the boss is on the map, it is dropped if the boss is beaten or leaks before that;
    /// asked for without one, as in <see cref="ModCustomBoss.OnMatchStart"/>, it comes in any case. It is gone with the match and isn't
    /// saved, so it doesn't come after a retry. Use the context that <paramref name="action"/> gets, not the one of the hook.
    /// </summary>
    public void After(float seconds, System.Action<BossContext> action)
    {
        if (action == null) throw new System.ArgumentNullException(nameof(action));
        Later?.Add(Frame, seconds, IsAlive ? OwnBoss!.Pointer : System.IntPtr.Zero, action);
    }

    /// <summary>What the boss does later, the same for all its contexts in a match</summary>
    internal DelayedActions<BossContext>? Later { get; set; }

    /// <summary>What the boss shows on the screen in this match</summary>
    internal BossHooks.Look Look { get; set; } = null!;

    /// <summary>
    /// A panel of the boss's own under its health bar: an icon, a line of text, a gauge, pips, and a line about the selected tower.
    /// Off until you set <see cref="BossPanel.Visible"/>, and new for each match.
    /// </summary>
    public BossPanel Panel => Look.Panel;

    /// <summary>How the bar of the boss's shield looks, which CBC shows by itself while the boss has one</summary>
    public BossShieldBar ShieldBar => Look.Shield;

    // ---- The boss itself ----

    /// <summary>
    /// Whether <see cref="OwnBoss"/> is there and not beaten. A beaten boss lies dying on the map for some seconds, with 0 health, before
    /// <c>OnTierDefeated</c>: in <c>OnTick</c>, ask this rather than whether <see cref="OwnBoss"/> is null before it attacks.
    /// </summary>
    public bool IsAlive => OwnBoss is {IsDestroyed: false, health: > 0};

    /// <summary>The health <see cref="OwnBoss"/> has left, or 0 without it. A shield is not part of it.</summary>
    public float Health => OwnBoss?.health ?? 0;

    /// <summary>The most health <see cref="OwnBoss"/> can have, or 0 without it</summary>
    public float MaxHealth => OwnBoss?.bloonModel?.maxHealth ?? 0;

    /// <summary><see cref="OwnBoss"/>'s health as a share of its most, from 0 to 1, or 0 without it</summary>
    public float HealthShare => MaxHealth > 0 ? Health / MaxHealth : 0;

    /// <summary>
    /// Gives <see cref="OwnBoss"/> health back, up to the most it can have. A skull it went past isn't told again, and the
    /// game doesn't stop it there again either. For a share: <c>context.Heal(context.MaxHealth * 0.05f)</c>.
    /// </summary>
    /// <returns>How much it got</returns>
    public float Heal(float amount) => BossBody.Heal(OwnBoss, amount);

    /// <summary>
    /// Puts a shield on <see cref="OwnBoss"/>, or adds to the one it has: health on top of its own, that hits take first. In
    /// the same measure as <see cref="MaxHealth"/>, after the match's Boss Health setting, so a tenth of the boss is
    /// <c>context.AddShield(context.MaxHealth * 0.1f)</c> in every match. It lasts until it is broken or
    /// <see cref="RemoveShield"/> takes it, and comes back with the boss in a continued game.
    /// </summary>
    /// <returns>How much shield the boss has now</returns>
    public float AddShield(float amount) => BossBody.AddShield(OwnBoss, amount, float.PositiveInfinity, Frame);

    /// <summary>
    /// The same, for a shield that is gone after <paramref name="seconds"/>, counted in simulation frames, however much is left
    /// of it. Adding to a shield makes all of it last until the later of the two times. Like a
    /// <see cref="BossTickContext.Freeze"/>, one with a time doesn't carry over Retry Last Round or Continue.
    /// </summary>
    /// <returns>How much shield the boss has now</returns>
    public float AddShield(float amount, float seconds) => BossBody.AddShield(OwnBoss, amount, seconds, Frame);

    /// <summary>Takes away the shield that <see cref="AddShield(float)"/> put on; one the boss's own model has stays</summary>
    /// <returns>Whether there was one</returns>
    public bool RemoveShield() => BossBody.RemoveShield(OwnBoss);

    /// <summary>
    /// Takes this much off the shield, for one that melts or is paid for: called every frame with less than 1, it adds up. One that
    /// comes to nothing is broken (<see cref="BossTickContext.ShieldBroken"/>), as if it was hit.
    /// </summary>
    /// <returns>How much is left of it</returns>
    public float DrainShield(float amount) => BossBody.DrainShield(OwnBoss, amount);

    /// <summary>What is left of the shield from <see cref="AddShield(float)"/>, or 0</summary>
    public float Shield => BossBody.Shield(OwnBoss);

    /// <summary>The most that shield has been since it was put on, or 0 without one: <c>Shield / MaxShield</c> is what a bar shows</summary>
    public float MaxShield => BossBody.MaxShield(OwnBoss);

    /// <summary>How long the shield lasts still: 0 without one, and <c>float.PositiveInfinity</c> for one without a time</summary>
    public float ShieldSecondsLeft => BossBody.ShieldSecondsLeft(OwnBoss, Frame);

    /// <summary>
    /// Makes <see cref="OwnBoss"/> move at <paramref name="multiplier"/> times its speed for <paramref name="seconds"/>: 0.5
    /// for half, 2 for double, 0 to stand still. A new call takes the place of the one before. The same rules for time as
    /// <see cref="BossTickContext.Freeze"/>; it is over when the tier is.
    /// </summary>
    /// <returns>Whether there was a boss to do it to</returns>
    public bool SetSpeed(float multiplier, float seconds) => BossBody.SetSpeed(OwnBoss, multiplier, seconds, Frame);

    /// <summary>
    /// The same for another bloon, such as those <see cref="BloonsNear(Bloon, float)"/> the boss: 1.5 for half as fast again. A new
    /// call takes the place of the one before. What is inside it moves as it always does.
    /// </summary>
    public bool SetBloonSpeed(Bloon bloon, float multiplier, float seconds) => bloon?.bloonModel is {isBoss: true}
        ? OwnBoss is { } own && own.Pointer == bloon.Pointer && SetSpeed(multiplier, seconds)
        : BloonSpeeds.Set(bloon, multiplier, seconds, Frame);

    /// <summary>Lets <see cref="OwnBoss"/> move at its own speed again</summary>
    /// <returns>Whether <see cref="SetSpeed"/> had changed it</returns>
    public bool ResetSpeed() => BossBody.ResetSpeed(OwnBoss);

    /// <summary>What <see cref="SetSpeed"/> multiplies the boss's speed by now, 1 when nothing</summary>
    public float SpeedMultiplier => BossBody.SpeedMultiplier(OwnBoss);

    /// <summary>
    /// How much further along the track <see cref="OwnBoss"/> can go before it leaks, or 0 without it. On most maps that is
    /// before the end of the path.
    /// </summary>
    public float DistanceToExit => BossTrack.DistanceToExit(OwnBoss);

    /// <summary>
    /// Moves <see cref="OwnBoss"/> along the track at once: a dash ahead, or back towards the start with a negative
    /// <paramref name="distance"/>. It never goes further than <paramref name="stopBefore"/> from the exit, so a dash doesn't
    /// make it leak, and never back out of the entrance.
    /// </summary>
    /// <returns>How far it moved: less than asked near the exit, 0 when it is there already</returns>
    public float Dash(float distance, float stopBefore = 20f) => BossBody.Dash(OwnBoss, distance, stopBefore);

    /// <summary>
    /// Nothing hurts <see cref="OwnBoss"/> for <paramref name="seconds"/>, as when the game's bosses are at a skull. Making it
    /// last longer is done by calling again; the same rules for time as <see cref="BossTickContext.Freeze"/>.
    /// </summary>
    /// <returns>Whether there was a boss to do it to</returns>
    public bool MakeInvulnerable(float seconds) => BossBody.MakeInvulnerable(OwnBoss, seconds, Frame);

    /// <summary>Ends <see cref="MakeInvulnerable"/> before its time; not what the game's own skulls do</summary>
    /// <returns>Whether it was on</returns>
    public bool EndInvulnerable() => BossBody.EndInvulnerable(OwnBoss);

    /// <summary>Whether nothing hurts <see cref="OwnBoss"/> now, from <see cref="MakeInvulnerable"/> or the game itself</summary>
    public bool IsInvulnerable => OwnBoss is {IsDestroyed: false, IsInvulnerable: true};

    /// <summary>
    /// The towers of one class, such as <c>TowerSet.Magic</c>, don't hurt <see cref="OwnBoss"/> for <paramref name="seconds"/>, and the
    /// game shows it. The game has one class at a time: a new call takes the place of the one before, and while it lasts, of what the
    /// host has of its own, such as Dreadbloon's armour, which is put back after. A paragon still does a part of its damage, and heroes
    /// and powers have no class. Like a <see cref="BossTickContext.Freeze"/>, it doesn't carry over Retry Last Round or Continue.
    /// Since CBC 2.20.0.
    /// <para>
    /// A player may have towers of one class only, and some setups allow no other: give it an end, or there is no way to win.
    /// </para>
    /// </summary>
    /// <param name="towers">Primary, Military, Magic or Support, and only one of them</param>
    /// <param name="seconds">How long, in simulation time; <c>float.PositiveInfinity</c> for the rest of the tier</param>
    /// <returns>Whether it is on: not without a boss, for no time, or for anything but one of the four</returns>
    public bool MakeImmune(TowerSet towers, float seconds) => BossBody.MakeImmune(OwnBoss, towers, seconds, Frame);

    /// <summary>Ends <see cref="MakeImmune"/> before its time; not what the host has of its own. Since CBC 2.20.0.</summary>
    /// <returns>Whether it was on</returns>
    public bool EndImmune() => BossBody.EndImmune(OwnBoss);

    /// <summary>
    /// The class of towers that doesn't hurt <see cref="OwnBoss"/> now, from <see cref="MakeImmune"/> or the host's own, or
    /// <c>TowerSet.None</c>. Since CBC 2.20.0.
    /// </summary>
    public TowerSet ImmuneTo => BossBody.ImmuneTo(OwnBoss);

    /// <summary>
    /// How long <see cref="MakeImmune"/> lasts still: 0 when it isn't on, and <c>float.PositiveInfinity</c> for the rest of the tier.
    /// Since CBC 2.20.0.
    /// </summary>
    public float ImmuneSecondsLeft => BossBody.ImmuneSecondsLeft(OwnBoss, Frame);

    /// <summary>The damage by class, which all contexts of a boss have in common</summary>
    internal BossHitters? Hitters { private get; set; }

    /// <summary>
    /// The class of towers that has done the most damage since the last skull of <see cref="OwnBoss"/>, or since it arrived:
    /// Primary, Military, Magic or Support, and <c>TowerSet.None</c> when none has done any. At a skull it is still about the
    /// time before it. It goes by the damage the game counts for each tower, which has the other bloons on the map in it too. Heroes
    /// have no class. A retry and a continued game begin to count again. Since CBC 2.20.0.
    /// </summary>
    public TowerSet HardestHittingClass => Hitters?.Most(OwnBoss, Frame) ?? TowerSet.None;

    /// <summary>
    /// The damage the towers of a class, or of several together, have done in that time, see <see cref="HardestHittingClass"/>. Since CBC 2.20.0.
    /// </summary>
    public long DamageFrom(TowerSet classes) => Hitters?.DamageFrom(OwnBoss, classes, Frame) ?? 0;

    /// <summary>
    /// How many seconds it is since the last skull of <see cref="OwnBoss"/>, or since it arrived; at a skull, since the one before
    /// it. Counted in simulation frames, and from 0 again after a retry. Since CBC 2.20.0.
    /// </summary>
    public float SecondsSinceSkull => Hitters?.SecondsSinceSkull(OwnBoss, Frame) ?? 0;

    // ---- Bloons ----

    /// <summary>
    /// Spawns some of the boss's own bloons on the track relative to <see cref="OwnBoss"/>, see
    /// <see cref="BossTickContext.SpawnOwned"/>
    /// </summary>
    public int SpawnOwned(string id, int count, float spacing, float offset = 0) =>
        BossSpawns.SpawnOwned(Manager, OwnBoss, id, count, spacing, offset);

    /// <summary>
    /// The boss's own bloons (<see cref="ModCustomBoss.OwnedBloonIds"/>) that are on the map now, wherever they came from
    /// </summary>
    public List<Bloon> OwnedBloons() => BossSpawns.OwnedOnMap(Manager, Boss, null);

    /// <summary>The same, only those of one <paramref name="id"/></summary>
    public List<Bloon> OwnedBloons(string id) => BossSpawns.OwnedOnMap(Manager, Boss, id);

    /// <summary>
    /// The bloons on the map within <paramref name="radius"/> of another, such as the boss, in the map's own units. Bosses and
    /// their segments are left out.
    /// </summary>
    public List<Bloon> BloonsNear(Bloon center, float radius) => BossSpawns.Near(Manager, center.Position.X, center.Position.Y, radius);

    /// <summary>The bloons on the map within <paramref name="radius"/> of a point; bosses and their segments are left out</summary>
    public List<Bloon> BloonsNear(float x, float y, float radius) => BossSpawns.Near(Manager, x, y, radius);

    // ---- Towers ----

    /// <summary>
    /// Every tower on the map, with or without the towers that other towers make, such as an Engineer's sentries
    /// </summary>
    public List<Tower> AllTowers(bool includeSubTowers) => BossTowerEffects.Near(Manager, 0, 0, float.PositiveInfinity, includeSubTowers);

    /// <summary>The towers within <paramref name="radius"/> of a bloon, see <see cref="BossTickContext.TowersNear(Bloon, float)"/></summary>
    public List<Tower> TowersNear(Bloon center, float radius) => TowersNear(center, radius, true);

    /// <summary>The same, with or without the towers that other towers make, such as an Engineer's sentries</summary>
    public List<Tower> TowersNear(Bloon center, float radius, bool includeSubTowers) => TowersNear(center.Position.X, center.Position.Y, radius, includeSubTowers);

    /// <summary>The towers within <paramref name="radius"/> of a point on the map</summary>
    public List<Tower> TowersNear(float x, float y, float radius) => TowersNear(x, y, radius, true);

    /// <summary>The same, with or without the towers that other towers make, such as an Engineer's sentries</summary>
    public List<Tower> TowersNear(float x, float y, float radius, bool includeSubTowers) => BossTowerEffects.Near(Manager, x, y, radius, includeSubTowers);

    /// <summary>Stops the tower attacking for some seconds, see <see cref="BossTickContext.Freeze"/> for the rules</summary>
    /// <returns>Whether the tower was not frozen before and is now</returns>
    public bool Freeze(Tower tower, float seconds) => BossTowerEffects.Apply(Manager, tower, BossTowerEffects.Freeze, seconds, Boss);

    /// <summary>The tower can't be sold for <paramref name="seconds"/>; the same rules as <see cref="Freeze"/></summary>
    /// <returns>Whether the tower could be sold before and can't now</returns>
    public bool LockSelling(Tower tower, float seconds) => BossTowerEffects.Apply(Manager, tower, BossTowerEffects.LockSelling, seconds, Boss);

    /// <summary>The tower can't be upgraded for <paramref name="seconds"/>; the same rules as <see cref="Freeze"/></summary>
    /// <returns>Whether the tower could be upgraded before and can't now</returns>
    public bool LockUpgrades(Tower tower, float seconds) => BossTowerEffects.Apply(Manager, tower, BossTowerEffects.LockUpgrades, seconds, Boss);

    /// <summary>
    /// The tower's activated abilities can't be used for <paramref name="seconds"/>, while it goes on attacking; the same
    /// rules as <see cref="Freeze"/>
    /// </summary>
    /// <returns>Whether its abilities could be used before and can't now</returns>
    public bool LockAbilities(Tower tower, float seconds) => BossTowerEffects.Apply(Manager, tower, BossTowerEffects.LockAbilities, seconds, Boss);

    /// <summary>
    /// The tower attacks at <paramref name="speed"/> times its speed for <paramref name="seconds"/>: 0.5 for half as often.
    /// Between 0.01 and 1; to stop it use <see cref="Freeze"/>. On top of the tower's upgrades and buffs, and works on
    /// paragons too. A new call from this boss takes the place of the one before; of two bosses the slowest counts. The same
    /// rules for time as <see cref="Freeze"/>.
    /// </summary>
    /// <returns>Whether the tower is slower for it now</returns>
    public bool SlowTower(Tower tower, float speed, float seconds) => BossTowerSlows.Apply(Manager, tower, speed, seconds, Boss);

    /// <summary>Ends this boss's freeze of the tower now, see <see cref="BossTickContext.Unfreeze"/></summary>
    /// <returns>Whether the tower was frozen and isn't now</returns>
    public bool Unfreeze(Tower tower) => BossTowerEffects.End(tower, BossTowerEffects.Freeze, Boss);

    /// <summary>Ends this boss's lock on selling the tower now; the same rules as <see cref="Unfreeze"/></summary>
    /// <returns>Whether the tower couldn't be sold and can now</returns>
    public bool UnlockSelling(Tower tower) => BossTowerEffects.End(tower, BossTowerEffects.LockSelling, Boss);

    /// <summary>Ends this boss's lock on upgrading the tower now; the same rules as <see cref="Unfreeze"/></summary>
    /// <returns>Whether the tower couldn't be upgraded and can now</returns>
    public bool UnlockUpgrades(Tower tower) => BossTowerEffects.End(tower, BossTowerEffects.LockUpgrades, Boss);

    /// <summary>Ends this boss's lock on the tower's abilities now; the same rules as <see cref="Unfreeze"/></summary>
    /// <returns>Whether the tower's abilities couldn't be used and can now</returns>
    public bool UnlockAbilities(Tower tower) => BossTowerEffects.End(tower, BossTowerEffects.LockAbilities, Boss);

    /// <summary>Ends this boss's <see cref="SlowTower"/> on the tower now</summary>
    /// <returns>Whether this boss had slowed it</returns>
    public bool UnslowTower(Tower tower) => BossTowerSlows.End(tower, Boss);

    /// <summary>
    /// Ends every freeze, lock and slow that this boss has on towers, such as when it is beaten. What another boss of the match
    /// has put on stays.
    /// </summary>
    public void ReleaseTowers()
    {
        BossTowerEffects.EndAll(Boss);
        BossTowerSlows.EndAll(Boss);
        Visuals.TowerMarks.RemoveAll(Boss);
    }

    /// <summary>Whether the tower is frozen by a boss now</summary>
    public bool IsFrozen(Tower tower) => BossTowerEffects.IsOn(tower, BossTowerEffects.Freeze);

    /// <summary>Whether a boss has locked the selling of the tower now</summary>
    public bool IsSellingLocked(Tower tower) => BossTowerEffects.IsOn(tower, BossTowerEffects.LockSelling);

    /// <summary>
    /// How long the tower is frozen still, whichever boss did it: 0 when it isn't, <c>float.PositiveInfinity</c> for as long as
    /// the match. For a countdown over a tower.
    /// </summary>
    public float FreezeSecondsLeft(Tower tower) => BossTowerEffects.SecondsLeft(tower, BossTowerEffects.Freeze, Frame);

    /// <summary>
    /// Takes a tower off the map for good, as if the boss ate it. <see cref="Freeze"/> is what the player can do something about; warn with
    /// <see cref="ShowRing(Tower, float, UnityEngine.Color)"/> first.
    /// </summary>
    /// <param name="tower">The tower</param>
    /// <param name="payBack">The share the player gets back of what it is worth, 0.7 for what most are sold for</param>
    /// <returns>Whether it was there</returns>
    public bool DestroyTower(Tower tower, float payBack = 0)
    {
        if (Sim is not { } sim || tower is not {IsDestroyed: false}) return false;
        var worth = tower.worth;
        sim.DestroyTower(tower, tower.owner);
        GiveCash(worth * System.Math.Clamp(payBack, 0, 1));
        return true;
    }

    // ---- The player's cash and lives ----

    /// <summary>The player's cash</summary>
    public double Cash => BossCash.Of(Sim);

    /// <summary>
    /// Takes cash from the player, as much as there is of <paramref name="amount"/>, in whole dollars. For a share:
    /// <c>context.TakeCash(context.Cash * 0.1)</c>.
    /// </summary>
    /// <returns>How much was taken, for a boss that gives it back or makes something of it</returns>
    public double TakeCash(double amount) => BossCash.Take(Sim, amount);

    /// <summary>
    /// Takes lives from the player, in whole ones, as when bloons leak: at none the game is lost. To never do that, leave one:
    /// <c>context.TakeLives(Math.Min(10, context.Lives - 1))</c>.
    /// </summary>
    /// <returns>How many it cost: none for a player whose lives can't be taken</returns>
    public double TakeLives(double amount) => BossCash.TakeLives(Sim, amount);

    /// <summary>
    /// Gives the player cash, in whole dollars, exactly as much: neither the setup's income settings nor Double Cash change it
    /// </summary>
    /// <returns>How much was given</returns>
    public double GiveCash(double amount) => BossCash.Give(Sim, amount);

    /// <summary>The player's lives</summary>
    public double Lives => Sim?.Health ?? 0;
}
