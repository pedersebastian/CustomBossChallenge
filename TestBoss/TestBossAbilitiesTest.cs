using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The abilities a boss lists at the start of a match (#448): each is done when it says, starts over with the next tier, and
/// one that throws is left out while the others go on
/// </summary>
public class TestBossAbilitiesTest : ToolkitTestBase
{
    private readonly List<string> done = [];

    // One of them throws on purpose
    protected override bool ExpectsHookFailures => true;

    private int Count(string what) => done.Count(entry => entry == what);

    private void Add(BossAbilities abilities) => abilities
        .OnArrival(c => done.Add($"arrival{c.Tier}"))
        .AtEachSkull(c => done.Add("skull"))
        .AtSkull(2, _ => done.Add("skull 2"))
        .AtSkull(9, _ => done.Add("skull 9"))
        .AtLastSkull(_ => done.Add("last skull"))
        .Every(1, _ => done.Add("every"))
        .Every(100, 0.5f, _ => done.Add("first"))
        .Every(c => c.Tier == 1 ? 1000 : 1, _ => done.Add("by tier"))
        .WhenHurt(0.02f, 1, 2, _ => done.Add("hurt"))
        .BelowHealth(0.9f, _ => done.Add("below"))
        .Every(0.25f, _ =>
        {
            done.Add("throws");
            throw new InvalidOperationException("on purpose");
        });

    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch(beforeStart: () =>
        {
            TestBossFull.AddAbilities = Add;
            TestBossFull.AtStart = c => c.After(2, later => done.Add("from the start"));
        }, tiers: 2);
        AssertEquals(Count("from the start"), 1, "Asked for at the start of the match, without a boss on the map");
        AssertEquals(Count("arrival1"), 1, "The arrival, once");
        AssertEquals(Count("throws"), 1, "One that throws is not done again");
        AssertEquals(Count("first"), 1, "The one with a first time of its own");
        var every = Count("every");
        yield return WaitFrames(180);
        AssertEquals(Count("every") - every, 3, "Every second, in three");
        AssertEquals((Count("hurt"), Count("below"), Count("by tier")), (0, 0, 0), "Nothing hurt it, and tier 1 has another time");

        var max = There.bloonModel.maxHealth;
        Hurt(There, max * 0.03f);
        yield return WaitFrames(3);
        AssertEquals(Count("hurt"), 1, "A hit of 3%");
        Hurt(There, max * 0.03f);
        yield return WaitFrames(3);
        AssertEquals(Count("hurt"), 1, "Not again while it rests");
        yield return WaitFrames(130);
        Hurt(There, max * 0.03f);
        yield return WaitFrames(3);
        AssertEquals(Count("hurt"), 2, "Again after two seconds");
        Hurt(There, max * 0.03f);
        yield return WaitFrames(3);
        AssertEquals(Count("below"), 1, "Below nine tenths, once");

        // Down through its skulls, however many this tier has
        var skulls = ModCustomBoss.SkullsOf(There.bloonModel)!.Length;
        for (var i = 0; i < 40 && Count("skull") < skulls; i++)
        {
            Hurt(There, max * 0.1f);
            yield return WaitFrames(20);
        }

        AssertEquals((Count("skull"), Count("skull 2"), Count("last skull"), Count("skull 9")), (skulls, skulls >= 2 ? 1 : 0, 1, 0), "The skulls");
        AssertEquals(HookCalls(Boss, "OnSkull"), skulls, "OnSkull is called as well");

        // Something later: done once, also when the one before it throws, and not by a boss that is gone
        yield return InHook(c =>
        {
            c.After(1, _ => throw new InvalidOperationException("on purpose"));
            c.After(1, later => done.Add($"later {later.Tier} {later.IsAlive}"));
            c.After(3, _ => done.Add("too late"));
        });
        yield return WaitFrames(50);
        AssertEquals(Count("later 1 True"), 0, "Not yet");
        yield return WaitFrames(20);
        AssertEquals(Count("later 1 True"), 1, "A second later");

        // The next tier starts over
        done.Clear();
        while (BossOnMap is { } boss && TierOnMap == 1)
        {
            Hurt(boss, max);
            yield return WaitFrames(30);
        }

        yield return WaitFrames(120);
        AssertEquals(done.Count, 0, "Nothing without a boss on the map: " + string.Join(",", done));
        InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.SpawnBoss(2, false);
        yield return WaitFor(() => TierOnMap == 2, "Tier 2", 10);
        yield return WaitFrames(150);
        AssertEquals(Count("too late"), 0, "It went with the boss that asked for it");
        AssertEquals((Count("arrival2"), Count("first"), Count("every"), Count("by tier"), Count("below")), (1, 1, 2, 2, 0), "Tier 2 starts over");
        AssertEquals(Count("throws"), 0, "The one that threw stays out for the match");
        yield return ToMainMenu();
    }
}
