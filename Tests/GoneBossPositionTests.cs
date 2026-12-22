using System.Collections;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// What docs/boss-mods.md says about an effect where the boss was (#510): in OnTierDefeated and OnLeak its display is still
/// where it was last seen on the map, and after them it isn't
/// </summary>
[FullSuiteOnly("beats a boss, and lets one leak")]
public class GoneBossPositionTest : BossHooksTest
{
    /// <summary>What a boss can move between two frames, and far less than from the map to where the game puts a gone display</summary>
    private const float Near = 10;

    protected override IEnumerator RunWithHooks()
    {
        yield return Check(false);
        yield return Check(true);
    }

    private static Vector3? DisplayOf(Bloon boss) => boss.GetUnityDisplayNode() is { } display && display != null ? display.transform.position : null;

    private IEnumerator Check(bool leak)
    {
        var how = leak ? "OnLeak" : "OnTierDefeated";
        var dcm = WeakDcm();
        if (leak) dcm.bloonModifiers.healthMultipliers.boss = 1;
        // Two tiers, so that the match isn't won with the first
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, new BossOptions {Boss = TestBoss, Tiers = 2, SpawnRounds = "40, 41"}));
        var sim = InGame.instance.bridge.Simulation;
        var manager = sim.map.spawner.bossBloonManager;
        manager.SpawnBoss(1, false);
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss", 10);
        var boss = manager.CurrentBoss!;
        // A boss doesn't leak in its first 180 frames
        var arrived = sim.time.elapsed + 240;
        yield return WaitForEachFrame(() => sim.time.elapsed >= arrived, "The boss arriving");

        var told = false;
        Vector3? inHook = null;
        Hooks.Gone = context => (told, inHook) = (true, DisplayOf(context.Bloon));
        if (leak) boss.SetPath(boss.path, boss.path.leakDist + boss.bloonModel.radius - 10, true);
        else ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));

        Vector3? before = null;
        yield return WaitForEachFrame(() =>
        {
            if (told) return true;
            before = DisplayOf(boss);
            return false;
        }, how, 60);
        var after = DisplayOf(boss);
        Hooks.Gone = null;
        Log($"{how}: {before} before, {inHook} in the hook, {after} after");
        Assert(before != null && inHook != null, $"{how}: the boss has a display");
        Assert(Vector3.Distance(before!.Value, inHook!.Value) < Near, $"{how}: the display is at {inHook}, and was last seen at {before}");
        Assert(after == null || Vector3.Distance(before.Value, after.Value) > Near, $"{how}: the display is still at {after} after the hook");
        if (leak) yield return WaitFor(() => Time.timeScale == 0, "The time standing still after a leak", 5);
        yield return ToMainMenu();
    }
}
