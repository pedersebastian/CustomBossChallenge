using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Visuals;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.TowerSelectionMenu;
using UnityEngine;

namespace CustomBossChallenge.Api.Testing;

// What a test does in a match: with the boss, its hooks, towers and bloons. All of it since CBC 2.19.0.
public abstract partial class BossModTest
{
    /// <summary>
    /// Mod Helper's, with both values in the message when they differ: "The tier: 2, expected 1". A number of another kind isn't
    /// equal, and then the message says the kinds: "5 (Single), expected 5 (Int32)". Since CBC 2.19.0.
    /// </summary>
    public new void AssertEquals(object? actual, object? expected, string? message = null)
    {
        if (!Equals(actual, expected)) Fail($"{message ?? "Not equal"}: {ComparedValues.Tell(actual, expected)}");
    }

    /// <summary>The simulation frame of the match, the same count as <see cref="BossContext.Frame"/>. Since CBC 2.19.0.</summary>
    protected static long MatchFrame => InGame.instance?.bridge?.Simulation is { } sim ? (long) sim.time.elapsed : 0;

    /// <summary>
    /// Waits for a number of simulation frames, 60 to a second of the game: what a boss's own times are counted in, whatever
    /// the speed of the game or the computer. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator WaitFrames(int frames)
    {
        var until = MatchFrame + frames;
        yield return WaitForEachFrame(() => MatchFrame >= until, $"{frames} simulation frames", 20 + frames / 30f);
    }

    /// <summary>
    /// Puts a tier of the match's boss on the map now, without playing to its round, and waits until it is there: for a test
    /// of what the boss does. Starts the round first when none is on, as the game starts no round while a boss that came
    /// between two is there. Give the setup <see cref="BossTestSetup.SpawnRounds"/> far ahead, so the game doesn't bring the
    /// tier a second time. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator SpawnTier(int tier)
    {
        StartRound();
        // It begins with the next simulation frame, and not at all when a boss is there before it
        yield return WaitForEachFrame(() => InGame.instance.bridge.AreRoundsActive(), "The round of the tier", 10);
        InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.SpawnBoss(tier, false);
        yield return WaitForEachFrame(() => TierOnMap == tier, $"Tier {tier} on the map", 10);
        yield return WaitFrames(SeenAfter);
    }

    /// <summary>
    /// CBC has seen a new tier after its first frame. One that is hit before that was past the skull when it was first seen, and
    /// <c>OnSkull</c> isn't called for it.
    /// </summary>
    private const int SeenAfter = 2;

    /// <summary>
    /// Plays the round that is on, or the next one, to its end at fast forward: CBC has saved it then
    /// (<see cref="HasSavedGame"/>). A round doesn't wait for a boss, but for every bloon, also those a boss goes on sending in:
    /// without towers to pop them, take them away with <paramref name="clearBloons"/>. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator PlayRound(bool clearBloons = false, float seconds = 120)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        var round = bridge.GetCurrentRound();
        var start = Time.realtimeSinceStartup;
        yield return WaitFor(() =>
        {
            if (Time.realtimeSinceStartup - start > seconds)
            {
                var left = BloonsOnMap();
                Fail($"Round {round + 1} didn't end in {seconds}s: {left.Count} bloons are on the map ({string.Join(", ", left.Select(bloon => bloon.bloonModel.id).Distinct().Take(5))})");
            }

            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            if (bridge.GetCurrentRound() > round) return true;
            if (clearBloons) ClearBloons();
            StartRound();
            return false;
        }, $"Round {round + 1} ending", seconds + 5);
    }

    /// <summary>
    /// Hits a bloon for this much, from no tower and whatever it is immune to. Its shield, and what makes a boss unhurtable for a
    /// moment, count as for any hit. Since CBC 2.19.0.
    /// </summary>
    protected static void Hurt(Bloon bloon, float damage) => BossHits.Hurt(bloon, damage);

    /// <summary>
    /// Hits the boss on the map for a share of its most health, 0.1 for a tenth. One that can't be hurt for a moment at its
    /// skulls stops at the next one, as the game's bosses do; another goes past them all, and <see cref="GoToSkull"/> stops at
    /// one. Since CBC 2.19.0.
    /// </summary>
    protected void HurtBoss(float share)
    {
        var boss = AssertNotNull(BossOnMap, "A boss is on the map to hit")!;
        Hurt(boss, boss.bloonModel.maxHealth * share);
    }

    /// <summary>
    /// Hits the boss until its <c>OnSkull</c> has been called for skull <paramref name="skull"/> of the tier on the map, counted
    /// from 1, waiting out the moments it can't be hurt; the helpers that shield a boss with Lych as its host are popped. A tier with fewer skulls fails the test. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator GoToSkull(int skull, float seconds = 60)
    {
        var boss = AssertNotNull(BossOnMap, "A boss is on the map")!;
        var shares = ModCustomBoss.SkullsOf(boss.bloonModel)?.OrderByDescending(share => share).ToArray() ?? [];
        if (skull < 1 || skull > shares.Length) Fail($"The tier has {shares.Length} skulls, not {skull}");
        var share = shares[skull - 1];
        yield return WaitFrames(SeenAfter);
        yield return WaitForEachFrame(() =>
        {
            if (boss.IsDestroyed) return true;
            if (boss.health <= Math.Ceiling((double) share * boss.bloonModel.maxHealth)) return true;
            // To the skull and not past it, so it stops there also when the boss has nothing that stops it
            BossHits.HurtPastHelpers(boss, (float) Math.Ceiling(boss.health - (double) share * boss.bloonModel.maxHealth));
            return false;
        }, $"The boss at skull {skull}", seconds);
        if (boss.IsDestroyed) Fail($"The boss was gone before skull {skull}");
        yield return WaitFrames(2);
    }

    /// <summary>
    /// Hits the boss on the map until it is beaten, waiting out the moments it can't be hurt and popping Lych's helpers, and then until it is gone: it lies dying
    /// for some seconds first, and <c>OnTierDefeated</c> comes after them. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator BeatBoss(float seconds = 60)
    {
        var boss = AssertNotNull(BossOnMap, "A boss is on the map to beat")!;
        var start = Time.realtimeSinceStartup;
        while (!boss.IsDestroyed && boss.health > 0)
        {
            if (Time.realtimeSinceStartup - start > seconds)
            {
                Fail($"The boss wasn't beaten in {seconds}s: {boss.health} of {boss.bloonModel.maxHealth} health is left, a shield of {BossBody.Shield(boss)}" +
                     (boss.IsInvulnerable ? ", and it can't be hurt" : "") + $". {HookTrace.CallsOf(BossHooks.OnMap is { } on ? Config.BossList.Name(on.Boss) : "")}");
            }

            BossHits.HurtPastHelpers(boss, boss.bloonModel.maxHealth);
            yield return null;
        }

        // Not its IsDestroyed: the game uses its bloons again
        yield return WaitForEachFrame(() => BossOnMap?.Pointer != boss.Pointer || boss.health > 0, "The beaten boss gone", seconds);
        yield return WaitFrames(2);
    }

    /// <summary>
    /// Runs something in the boss's next <c>OnTick</c>, with the context the boss gets there: for trying an attack a boss has
    /// as a method, <c>InHook(boss, context => boss.Blizzard(context))</c>, or a member of <see cref="BossContext"/>. The test
    /// fails with what it throws. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator InHook(ModCustomBoss boss, Action<BossTickContext> act)
    {
        Exception? failure = null;
        BossHooks.RunNextTick(boss.Boss, context =>
        {
            try
            {
                act(context);
            }
            catch (Exception e)
            {
                failure = e;
            }
        });
        yield return WaitForEachFrame(() => !BossHooks.WaitsForTick(boss.Boss), $"{boss.BossName}'s next tick: is it in the match, and the game not paused?", 10);
        if (failure != null) Fail($"In {boss.BossName}'s hook: {failure.Message}\n{failure.StackTrace}");
    }

    /// <summary>
    /// Places a tower of the match for nothing, such as <c>"DartMonkey-020"</c>, and gives it. The centre of the map is 0, 0; the
    /// map must have room there. Since CBC 2.19.0.
    /// </summary>
    protected Tower PlaceTower(string id, float x, float y)
    {
        var before = TowersOnMap.Select(tower => tower.Pointer).ToHashSet();
        CreateTowerAt(InGame.instance.bridge, new Vector2(x, y), InGame.instance.bridge.Model.GetTowerFromId(id), costOverride: 0);
        var placed = TowersOnMap.FirstOrDefault(tower => !before.Contains(tower.Pointer));
        if (placed == null) Fail($"{id} wasn't placed at {x}, {y}: is there room for it?");
        return placed!;
    }

    /// <summary>
    /// Sells the tower as the player does, so Mod Helper's <c>OnTowerSold</c> is called. The game's Sell button is off for a tower
    /// that a boss has locked: the test fails when it is sold and <paramref name="canSell"/> says it can't be, or the other way
    /// round. Since CBC 2.19.0.
    /// </summary>
    protected IEnumerator SellTower(Tower tower, bool canSell = true)
    {
        var pointer = tower.Pointer;
        // The game asks this at the button only
        if (!tower.IsSellingBlocked) InGame.instance.SellTower(InGame.instance.bridge.GetInputId(), tower.GetTowerToSim());
        yield return WaitFrames(3);
        AssertEquals(TowersOnMap.All(there => there.Pointer != pointer), canSell, "The tower was sold");
    }

    /// <summary>
    /// Selects the tower as the player does, or nothing with null, and lets the game draw it: for
    /// <see cref="TowerTextOnScreen"/>. Since CBC 2.19.0.
    /// </summary>
    protected static IEnumerator SelectTower(Tower? tower)
    {
        if (tower == null) TowerSelectionMenu.instance.DeselectTower();
        else TowerSelectionMenu.instance.SelectTower(tower.GetTowerToSim());
        yield return DrawFrames();
    }

    /// <summary>The towers on the map. Since CBC 2.19.0.</summary>
    protected static List<Tower> TowersOnMap => InGame.instance.GetTowers().Where(tower => tower is {IsDestroyed: false}).ToList();

    /// <summary>The bloons of an id on the map, such as a minion's; all but the boss when nothing is said. Since CBC 2.19.0.</summary>
    protected static List<Bloon> BloonsOnMap(string? id = null) => InGame.instance.GetBloons()
        .Where(bloon => bloon is {IsDestroyed: false} && (id != null ? bloon.bloonModel?.id == id : bloon.bloonModel is {isBoss: false})).ToList();

    /// <summary>
    /// Takes the bloons of an id off the map, or all but the boss, without popping them, so they don't disturb the rest of the
    /// test. Since CBC 2.19.0.
    /// </summary>
    protected static void ClearBloons(string? id = null)
    {
        foreach (var bloon in BloonsOnMap(id)) bloon.Destroy();
    }

    // ---- What the boss shows ----

    /// <summary>The boss's panel as it is on the screen (<see cref="BossContext.Panel"/>), or null while it shows none. Since CBC 2.19.0.</summary>
    protected static GameObject? PanelOnScreen(ModCustomBoss boss) => BossPanels.PanelOf(boss.Boss);

    /// <summary>The bar of the boss's shield as it is on the screen, or null while there is none. Since CBC 2.19.0.</summary>
    protected static GameObject? ShieldBarOnScreen => BossPanels.ShieldBar;

    /// <summary>How full that bar is, 0 to 1, or null while there is none. Since CBC 2.19.0.</summary>
    protected static float? ShieldOnScreen => BossPanels.ShieldShown;

    /// <summary>The colour that a boss's <c>GlowScreen</c> has on the screen now, or null when there is none. Since CBC 2.19.0.</summary>
    protected static UnityEngine.Color? ScreenGlowNow => ScreenGlow.Now?.Color;

    /// <summary>What is said about the selected tower (<see cref="BossPanel.TowerText"/>), or null when nothing is. Since CBC 2.19.0.</summary>
    protected static string? TowerTextOnScreen => BossPanels.TowerLine;

    /// <summary>
    /// The rings a boss shows on the map (<see cref="BossContext.ShowRing(float, float, float, float, Color)"/>): where they are, how wide,
    /// and how much of their time is gone, 0 to 1. Since CBC 2.19.0.
    /// </summary>
    protected static List<(float X, float Y, float Radius, float Share)> RingsOnMap(ModCustomBoss boss) => BossMapRings.Shown(MatchFrame)
        .Where(ring => ring.Owner == boss.Boss).Select(ring => (ring.X, ring.Y, ring.Radius, ring.Share)).ToList();

    /// <summary>The towers a boss has marked (<see cref="BossContext.MarkTower"/>), and how much of the time is gone, 0 to 1. Since CBC 2.19.0.</summary>
    protected static List<(Tower Tower, float Share)> MarksOnMap(ModCustomBoss boss) => TowerMarks.Shown(MatchFrame)
        .Where(mark => mark.Owner == boss.Boss).Select(mark => (mark.Tower, mark.Share)).ToList();

    /// <summary>
    /// The music that is played for the boss on the map: the name of your mod's file, or the game's name for the host's. Null when the
    /// map's own is played. Since CBC 2.19.0.
    /// </summary>
    protected static string? MusicPlaying => BossMusic.Now;

    /// <summary>
    /// The boss's <see cref="ModCustomBoss.BodyModel"/> as it is on the map, with its parts below it by their names in the file; null while
    /// it isn't there. Since CBC 2.19.0.
    /// </summary>
    protected static GameObject? ModelOnMap(ModCustomBoss boss) => BodyModels.Now(boss.Boss)?.Root is { } root && root != null ? root : null;

    /// <summary>The animation that plays on it, over the one that goes round, or null. Since CBC 2.19.0.</summary>
    protected static string? AnimationPlaying(ModCustomBoss boss) => BodyModels.Now(boss.Boss)?.Playing;

    /// <summary>
    /// The animations of the boss's model that were started in this session, also those that are over, the last one last: Spawn may have
    /// been played before a test gets to look. Since CBC 2.19.0.
    /// </summary>
    protected static List<string> AnimationsStarted(ModCustomBoss boss) => BodyModels.Log.Where(started => started.Boss == boss.Boss)
        .Select(started => started.Animation).ToList();

    /// <summary>The animation that goes round, or null. Since CBC 2.19.0.</summary>
    protected static string? AnimationLooping(ModCustomBoss boss) => BodyModels.Now(boss.Boss)?.Loop;

    /// <summary>Lets the game draw some frames, so what the boss shows has followed what it said. Since CBC 2.19.0.</summary>
    protected static IEnumerator DrawFrames(int frames = 3)
    {
        for (var i = 0; i < frames; i++) yield return null;
    }
}
