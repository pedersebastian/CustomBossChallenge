using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// TowersNear gives an Engineer's sentries like any other tower, also when the Engineer is outside the radius, and leaves
/// them out when a boss asks for that (#513)
/// </summary>
public class TowersNearTest : ContinueTestBase
{
    private const string EngineerId = "EngineerMonkey";
    private const float WholeMap = 5000;

    private static Tower? Find(bool sentry) => InGame.instance.GetTowers().ToArray()
        .FirstOrDefault(tower => !tower.IsDestroyed && (sentry ? tower.towerModel.baseId.Contains("Sentry") : tower.towerModel.baseId == EngineerId));

    private static bool Has(List<Tower> towers, Tower tower) => towers.Any(found => found.Pointer == tower.Pointer);

    protected override IEnumerator Run()
    {
        yield return StartCustomGame(new BossOptions {Tiers = 1, SpawnRounds = "45"}, Challenge(39, 0.1f).Build());
        var bridge = InGame.instance.bridge;
        CreateTowerAt(bridge, new Vector2(-40, 40), Game.instance.model.GetTowerFromId(EngineerId + "-200"), costOverride: 0);
        yield return WaitFor(() => Find(false) != null, "The Engineer placed");
        bridge.StartRound();
        yield return WaitFor(() => Find(true) != null, "A sentry", 60);

        // All in one frame from here: a sentry only lasts for a time
        var engineer = Find(false)!;
        var sentry = AssertNotNull(Find(true), "The sentry is still there")!;
        var manager = bridge.Simulation.map.spawner.bossBloonManager;
        var tick = new BossTickContext {Manager = manager};
        var skull = new BossSkullContext {Manager = manager};

        Check("OnTick", engineer, sentry, tick.TowersNear(0, 0, WholeMap), tick.TowersNear(0, 0, WholeMap, true), tick.TowersNear(0, 0, WholeMap, false));
        Check("OnSkull", engineer, sentry, skull.TowersNear(0, 0, WholeMap), skull.TowersNear(0, 0, WholeMap, true), skull.TowersNear(0, 0, WholeMap, false));

        // Only the sentry is within the radius: there is a tower near, and none that a player placed
        var (x, y) = (sentry.Position.X, sentry.Position.Y);
        Assert(Has(tick.TowersNear(x, y, 1), sentry), "A sentry is found without its Engineer");
        Assert(!Has(tick.TowersNear(x, y, 1), engineer), "The Engineer is outside the radius");
        AssertEquals(tick.TowersNear(x, y, 1, false).Count, 0, "Towers near the sentry without sub-towers");
        yield return ToMainMenu();
    }

    private void Check(string hook, Tower engineer, Tower sentry, List<Tower> standard, List<Tower> with, List<Tower> without)
    {
        Assert(Has(standard, engineer) && Has(standard, sentry), $"{hook}: the Engineer and its sentry are included when nothing is said");
        Assert(Has(with, engineer) && Has(with, sentry), $"{hook}: the Engineer and its sentry are included when asked for");
        Assert(Has(without, engineer), $"{hook}: the Engineer is there without sub-towers");
        Assert(!Has(without, sentry), $"{hook}: the sentry is left out without sub-towers");
    }
}
