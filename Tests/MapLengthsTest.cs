using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// How far a boss walks on the maps is what <see cref="MapLengths"/> says (#575): a boss is timed from where it comes in until
/// it leaks, on some maps, and every map of the game's has a length. With <c>CBC_MAP_LENGTHS=1</c> it times them all, and logs
/// the lines for MapLengths.cs.
/// </summary>
[FullSuiteOnly("times a boss walking out of several maps")]
public class MapLengthsTest : CustomBossTest
{
    public const string EnvironmentVariable = "CBC_MAP_LENGTHS";

    /// <summary>The Map Editor's empty map, which has no track</summary>
    private const string EmptyMap = "BaseEditorMap";

    /// <summary>
    /// An ordinary map; one whose longest path isn't the boss's; one where the boss goes faster than its speed; and one where
    /// its path leads into others
    /// </summary>
    private static readonly string[] Checked = {"Tutorial", "LastResort", "TrickyTracks", "Workshop"};

    /// <summary>
    /// The simulation frames a boss stands still when it comes in, whatever its speed: the same with 5 and with 20 times the speed
    /// </summary>
    private const int ArrivalFrames = 179;

    /// <summary>Fast, but so that a few frames more or less don't matter</summary>
    private const float Speed = 5;

    protected override IEnumerator Run()
    {
        var maps = new List<string>();
        foreach (var map in GameData.Instance.mapSet.Maps.items)
        {
            if (map != null && !string.IsNullOrEmpty(map.id) && map.id != EmptyMap) maps.Add(map.id);
        }

        var all = System.Environment.GetEnvironmentVariable(EnvironmentVariable) == "1";
        var wrong = new List<string>();
        foreach (var map in all ? maps.ToArray() : Checked)
        {
            var length = 0;
            yield return Time(map, measured => length = measured);
            var known = MapLengths.Of(map);
            Log($"[\"{map}\"] = {length}, // {known} in MapLengths");
            if (Math.Abs(length - known) > 5 + known * 0.02) wrong.Add($"{map} is {length}, not {known}");
        }

        AssertEquals(string.Join("; ", wrong), "", $"Lengths that differ ({EnvironmentVariable}=1 measures them all)");
        AssertEquals(string.Join(", ", maps.Where(map => MapLengths.Of(map) == 0)), "",
            $"Maps without a length: measure them with {EnvironmentVariable}=1 and add them to Config/MapLengths.cs");
    }

    private IEnumerator Time(string map, Action<int> measured)
    {
        var dcm = BaseDcm();
        dcm.map = map;
        dcm.bloonModifiers.bossSpeedMultiplier = Speed;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, new BossOptions {Boss = BossType.Vortex, Tiers = 1, SpawnRounds = "40"}));
        var bridge = InGame.instance.bridge;
        var sim = bridge.Simulation;
        var manager = sim.map.spawner.bossBloonManager;
        manager.SpawnBoss(1, false);
        yield return WaitForEachFrame(() => manager.CurrentBoss != null, $"{map}: the boss", 10);
        var boss = manager.CurrentBoss!;
        var speed = boss.bloonModel.Speed;
        var start = sim.time.elapsed;
        var last = start;
        bridge.SetFastForward(true);
        yield return WaitForEachFrame(() =>
        {
            if (boss.IsDestroyed || sim.GameOver) return true;
            last = sim.time.elapsed;
            return false;
        }, $"{map}: the boss to leak", 60);
        measured((int) Math.Round((last - start - ArrivalFrames) * speed / 60));
        yield return ToMainMenu();
    }
}
