using System;
using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The Ice Monkey paragon slows the game's bosses, most while its ability is on: a boss that says
/// <see cref="ModCustomBoss.IgnoresSlows"/> walks on as before, and one that doesn't is slowed as the game made it
/// </summary>
[FullSuiteOnly("waits for the paragon's ability twice")]
public class TestBossSlowTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        var (slowest, never) = (1f, 1f);
        yield return Slowest(false, share => slowest = share);
        yield return Slowest(true, share => never = share);
        Log($"slowest x{slowest:0.000}, and x{never:0.000} when it ignores slows");
        Assert(slowest < 0.6f, $"The paragon slows a boss: {slowest}");
        Assert(never > 0.98f, $"This one isn't slowed: {never}");
    }

    /// <summary>
    /// The least of its speed that the boss has while the paragon's ability is on. Each in a match of its own: a slow that is on
    /// stays, and the ability takes long to come back.
    /// </summary>
    private IEnumerator Slowest(bool ignores, Action<float> tell)
    {
        yield return StartMatch(1000);
        TestBossFull.NeverSlowed = ignores;
        ClearBloons();
        var plain = 0f;
        yield return Walk(d => plain = d);
        PlaceTower("IceMonkey-Paragon", 100, 40);
        InGame.instance.bridge.SetFastForward(true);
        foreach (var ability in InGame.instance.bridge.GetAllAbilities(-1, true)) ability.ability.Activate(true);
        var least = 1f;
        for (var second = 0; second < 13; second++)
        {
            There.SetHealth(There.bloonModel.maxHealth);
            yield return Walk(d => least = Math.Min(least, d / plain));
        }

        tell(least);
        yield return ToMainMenu();
    }

    /// <summary>How far it gets in a second</summary>
    private IEnumerator Walk(Action<float> tell)
    {
        var (from, frame) = (There.DistanceTraveled, MatchFrame);
        yield return WaitFrames(60);
        tell((There.DistanceTraveled - from) * 60 / (MatchFrame - frame));
    }
}
