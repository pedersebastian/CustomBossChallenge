using System.Collections;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The Ice Monkey and Sniper Monkey paragons make a boss skip what it does at its next skull. One that says
/// <see cref="ModCustomBoss.IgnoresSkullSkips"/> uses the skip up and doesn't skip; one that doesn't is as the game made it
/// </summary>
public class TestBossSkullSkipTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch();
        yield return AtSkull(1, false);
        TestBossFull.NeverSkips = true;
        // The boss bar would promise a skip that doesn't come
        InGame.instance.bridge.Simulation.blockNextBossSkull = true;
        yield return WaitFrames(3);
        AssertEquals(InGame.instance.bridge.Simulation.blockNextBossSkull, false, "The skip is gone before the skull");
        yield return AtSkull(2, true);
        AssertEquals(HookCalls(Boss, nameof(Boss.OnSkull)), 2, "OnSkull is told of both");
        yield return ToMainMenu();
    }

    private IEnumerator AtSkull(int skull, bool stops)
    {
        var sim = InGame.instance.bridge.Simulation;
        var trigger = There.GetBloonBehavior<HealthPercentTrigger>();
        trigger.hasIgnoredTrigger = false;
        sim.blockNextBossSkull = true;
        yield return GoToSkull(skull);
        AssertEquals(sim.blockNextBossSkull, false, $"The skip is used up at skull {skull}");
        AssertEquals(trigger.hasIgnoredTrigger, !stops, $"Whether skull {skull} was skipped");
        yield return WaitFrames(60);
    }
}
