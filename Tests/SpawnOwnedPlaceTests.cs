using System;
using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Tests;

/// <summary>
/// SpawnOwned puts a boss's bloons where it is told from the boss (#447), on the boss's own path: also on maps whose path
/// starts off the map, where the game counts a new bloon's distance from its edge, and on Balance, where bosses have a
/// path of their own. One that would go past the exit is put just before it, so it is seen before it leaks.
/// </summary>
[FullSuiteOnly("places bloons on several maps")]
public class SpawnOwnedPlaceTest : BossHooksTest
{
    private const string Minion = "Red";

    /// <summary>What a bloon goes by itself each frame: enough to leak from just before the exit in two seconds</summary>
    private const float Speed = 0.05f;

    protected override IEnumerator RunWithHooks()
    {
        Hooks.Owns.Add(Minion);
        Hooks.HandleOwnedLeaks = true;
        foreach (var map in new[] {"Tutorial", "SpaPits", "Balance"}) yield return PlaceOn(map);
    }

    private IEnumerator PlaceOn(string map)
    {
        var dcm = WeakDcm();
        dcm.map = map;
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        dcm.bloonModifiers.bossSpeedMultiplier = 0.1f;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "40"}));
        var model = InGame.instance.GetGameModel().GetBloon(Minion);
        model.speedFrames = Speed;
        model.speed = Speed * 60;
        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        manager.SpawnBoss(1, false);
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss", 10);
        var boss = manager.CurrentBoss!;
        boss.SetPath(boss.path, boss.path.Length / 2, true);

        // Three around the boss, 45 apart, looked at in the same frame, before any of them moves
        AssertEquals(BossSpawns.SpawnOwned(manager, boss, Minion, 3, 45, -30), 3, $"{map}: three around the boss");
        var placed = Placed();
        AssertEquals(placed.Length, 3, $"{map}: they are on the map");
        for (var i = 0; i < placed.Length; i++)
        {
            var (path, distance) = placed[i];
            AssertEquals(path, boss.path.def.pathId, $"{map}: the path of bloon {i + 1}");
            var expected = boss.DistanceTraveled - 30 + i * 45;
            Assert(Math.Abs(distance - expected) < 1, $"{map}: bloon {i + 1} is at {distance:0.0}, not {expected:0.0}");
        }

        // Behind the way in, and past the exit
        foreach (var bloon in InGame.instance.GetBloons().Where(bloon => bloon.bloonModel.id == Minion)) bloon.Destroy();
        yield return WaitFor(() => Placed().Length == 0, "The first ones gone", 5);
        var leaks = Hooks.OwnedLeaks;
        var ends = 2 * boss.path.Length;
        AssertEquals(BossSpawns.SpawnOwned(manager, boss, Minion, 2, 2 * ends, -ends), 2, $"{map}: one past each end");
        placed = Placed();
        var entry = BossTrack.EntryOf(boss.path, model.radius);
        var last = BossTrack.ExitOf(boss.path, model.radius) - SpawnPlan.ExitMargin;
        Assert(Math.Abs(placed[0].Distance - entry) < 1, $"{map}: {placed[0].Distance:0.0}, comes in at {entry:0.0}");
        Assert(Math.Abs(placed[1].Distance - last) < 1, $"{map}: {placed[1].Distance:0.0}, last place {last:0.0}");
        var sim = InGame.instance.bridge.Simulation;
        var since = sim.time.elapsed;
        yield return WaitForEachFrame(() => sim.time.elapsed >= since + 20, "Some frames", 10);
        AssertEquals(Hooks.OwnedLeaks, leaks, $"{map}: none leaks at once");
        yield return WaitFor(() => Hooks.OwnedLeaks == leaks + 1, $"{map}: the last one leaking", 20);
        AssertEquals(Placed().Length, 1, $"{map}: the first one is still there");
        yield return ToMainMenu();
    }

    /// <summary>The path and distance of each of the boss's bloons, from the start of the track on</summary>
    private static (string Path, float Distance)[] Placed() => InGame.instance.GetBloons()
        .Where(bloon => bloon.bloonModel.id == Minion && !bloon.IsDestroyed)
        .Select(bloon => (bloon.path.def.pathId, bloon.DistanceTraveled))
        .OrderBy(bloon => bloon.DistanceTraveled)
        .ToArray();
}
