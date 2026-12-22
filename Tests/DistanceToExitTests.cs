using System;
using System.Collections;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Tests;

/// <summary>
/// DistanceToExit is how far a boss can go before it leaks (#514): a boss put forward a little at a time leaks where it
/// says, on maps where that is before the end of the path and where it is the end, down another path than the boss's usual
/// one, and for bosses of different sizes
/// </summary>
[FullSuiteOnly("walks a boss out of several maps")]
public class DistanceToExitTest : BossHooksTest
{
    /// <summary>The boss is moved this much at a time, and walks a little by itself</summary>
    private const float Step = 2;
    private const float Tolerance = 2 * Step;

    /// <summary>A boss doesn't leak in its first 180 frames, wherever it is put</summary>
    private const int Arriving = 240;

    protected override IEnumerator RunWithHooks()
    {
        yield return WalkOut("Tutorial", 40);
        yield return WalkOut("Tutorial", 15);
        yield return WalkOut("Cornfield", 40);
        // The path ends before the boss is its radius past leakDist
        yield return WalkOut("SpaPits", 40);
        // Paths of the same map: the boss's own, and another of them
        yield return WalkOut("LuminousCove", 40, 1);
        // Paths that lead into each other, and one of the boss's own
        yield return WalkOut("Balance", 40);
    }

    private IEnumerator WalkOut(string map, float radius, int? pathIndex = null)
    {
        var dcm = WeakDcm();
        dcm.map = map;
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        dcm.bloonModifiers.bossSpeedMultiplier = 0.1f;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "40"}));
        foreach (var model in InGame.instance.GetGameModel().bloons.Where(bloon => bloon.id.StartsWith(TestBossName))) model.radius = radius;
        Hooks.DistanceToExit = -1;
        yield return WaitFor(() => Hooks.DistanceToExit >= 0, "A tick");
        AssertEquals(Hooks.DistanceToExit, 0f, "Without a boss on the map");

        var sim = InGame.instance.bridge.Simulation;
        var manager = sim.map.spawner.bossBloonManager;
        manager.SpawnBoss(1, false);
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss", 10);
        var boss = manager.CurrentBoss!;
        yield return Frames(Arriving);
        var path = pathIndex is { } index ? sim.map.pathManager.paths[index] : boss.path;
        boss.SetPath(path, path.Length / 2, true);
        yield return Frames(6);
        var where = $"{map} {path.def.pathId}, radius {radius}";
        var far = Hooks.DistanceToExit;
        var exit = boss.DistanceTraveled + far;
        Assert(far > 0, $"{where}: {far} left half way");

        // As far as a boss that wants to stop 10 before the exit goes: it is still there
        boss.SetPath(path, exit - 10, true);
        yield return Frames(10);
        Assert(!boss.IsDestroyed && !sim.GameOver, $"{where}: it leaked before the exit at {exit:0.0}");
        Assert(Math.Abs(Hooks.DistanceToExit - 10) <= Tolerance, $"{where}: {Hooks.DistanceToExit} left, 10 before the exit");

        var last = boss.DistanceTraveled;
        while (!boss.IsDestroyed && !sim.GameOver && last < exit + 40)
        {
            last = boss.DistanceTraveled;
            boss.SetPath(path, last + Step, true);
            yield return Frames(4);
        }

        Log($"{where}: last seen at {last:0.0}, exit {exit:0.0}, path's end {path.Length:0.0}");
        Assert(boss.IsDestroyed, $"{where}: it didn't leak at {exit:0.0}, it is at {last:0.0}");
        Assert(Math.Abs(last - exit) <= Tolerance, $"{where}: it leaked at {last:0.0}, not {exit:0.0}");
        AssertEquals(string.Join(",", Hooks.LeakedTiers), "1", $"{where}: OnLeak");
        Hooks.LeakedTiers.Clear();
        yield return ToMainMenu();
    }

    /// <summary>Waits for simulation frames: a boss that is moved faster than they come is out before the game sees it</summary>
    private IEnumerator Frames(int count)
    {
        var sim = InGame.instance.bridge.Simulation;
        var until = sim.time.elapsed + count;
        yield return WaitForEachFrame(() => sim.time.elapsed >= until || sim.GameOver, "Simulation frames", 20);
    }
}
