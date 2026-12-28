using System.Collections;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>What a boss does to itself from a hook: its health, a shield, its speed, a dash and not being hurt</summary>
public class TestBossBodyTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        var broken = 0;
        yield return StartMatch(beforeStart: () => TestBossFull.AddAbilities = abilities => abilities.WhenShieldBroken(_ => broken++));
        var max = There.bloonModel.maxHealth;
        Log($"max health {max}");

        // Health
        Hurt(There, max * 0.05f);
        yield return InHook(c =>
        {
            AssertEquals(c.Health, (float) There.health, "The context's health");
            AssertEquals(c.MaxHealth, (float) max, "The context's most health");
            AssertEquals((c.BossHealthSetting, c.BossSpeedSetting), (10f, 0.5f), "The match's settings for bosses");
            AssertEquals(c.MaxHealth, Boss.TierHealth[0] * c.BossHealthSetting, "Its health with the setting");
            var before = c.Health;
            AssertEquals(c.Heal(100), 100f, "Healed by 100");
            AssertEquals(c.Health, before + 100, "The health after it");
            AssertEquals(c.Heal(max * 10), max - before - 100, "Healed no further than its most");
            AssertEquals((c.Heal(5), c.Heal(-5), c.Heal(float.NaN)), (0f, 0f, 0f), "Nothing to heal, a negative and no number");
        });

        // A shield takes the hits, whatever the match's Boss Health is
        yield return InHook(c =>
        {
            AssertEquals((c.Shield, c.MaxShield, c.ShieldSecondsLeft), (0f, 0f, 0f), "No shield");
            Assert(!c.RemoveShield(), "There is no shield to remove");
            AssertEquals(c.AddShield(500), 500f, "A shield of 500");
            AssertEquals((c.Shield, c.MaxShield, c.ShieldSecondsLeft), (500f, 500f, float.PositiveInfinity), "The shield");
        });
        var health = There.health;
        Hurt(There, 200);
        yield return InHook(c =>
        {
            AssertEquals((c.Shield, c.MaxShield, c.Health), (300f, 500f, (float) health), "The shield took the hit");
            AssertEquals(c.AddShield(100), 400f, "Added to it");
            AssertEquals(c.MaxShield, 500f, "The most it was");
            AssertEquals(c.AddShield(200), 600f, "Added past what it was");
            AssertEquals(c.MaxShield, 600f, "The most it was, now more");
            Assert(c.RemoveShield(), "The shield was removed");
            AssertEquals((c.Shield, There.HasArmour), (0f, false), "The game has no armour on it either");
        });
        Hurt(There, 200);
        AssertEquals(There.health, health - 200, "Without it a hit takes health");

        // One with a time is over by itself, and one that is broken leaves nothing behind
        yield return InHook(c => AssertEquals(c.AddShield(300, 1), 300f, "A shield for a second"));
        yield return WaitFrames(30);
        yield return InHook(c =>
        {
            AssertEquals(c.Shield, 300f, "Half a second later");
            AssertNear(c.ShieldSecondsLeft, 0.5f, 0.2f, "Its seconds left");
        });
        yield return WaitFrames(40);
        yield return InHook(c => AssertEquals(c.Shield, 0f, "After its second"));
        yield return InHook(c => c.AddShield(300, 1));
        Hurt(There, 5000);
        yield return InHook(c =>
        {
            AssertEquals(c.Shield, 0f, "Broken");
            AssertEquals(c.AddShield(50), 50f, "A new one after a broken one");
            AssertEquals(c.ShieldSecondsLeft, float.PositiveInfinity, "The time of the broken one is forgotten");
            c.RemoveShield();
        });

        // Told when it is broken or melted away, and not when it is over or taken
        yield return WaitFrames(3);
        AssertEquals(broken, 1, "The shield that was broken");
        yield return InHook(c => c.AddShield(300, 0.5f));
        yield return WaitFrames(40);
        yield return InHook(c =>
        {
            AssertEquals(c.Shield, 0f, "Over after half a second");
            AssertEquals(c.DrainShield(5), 0f, "Nothing to drain");
            c.AddShield(100);
            AssertEquals((c.DrainShield(0.4f), c.DrainShield(0.4f), c.DrainShield(0.4f)), (100f, 100f, 99f), "Less than one at a time adds up");
            AssertEquals((c.DrainShield(-5), c.DrainShield(float.NaN), c.MaxShield), (99f, 99f, 100f), "A negative, no number, and the most it was");
        });
        yield return WaitFrames(3);
        AssertEquals(broken, 1, "One that ran out isn't broken, and one that melts isn't yet");
        yield return InHook(c => AssertEquals(c.DrainShield(1000), 0f, "Melted away"));
        yield return WaitFrames(3);
        AssertEquals((broken, There.HasArmour), (2, false), "One that melted away is broken");

        // Not being hurt
        health = There.health;
        yield return InHook(c =>
        {
            Assert(!c.IsInvulnerable, "It can be hurt");
            Assert(c.MakeInvulnerable(1) && c.IsInvulnerable, "Now it can't");
        });
        Hurt(There, 100);
        AssertEquals(There.health, health, "A hit does nothing");
        yield return WaitFrames(70);
        yield return InHook(c => Assert(!c.IsInvulnerable, "Over after a second"));
        Hurt(There, 100);
        AssertEquals(There.health, health - 100, "A hit counts again");
        yield return InHook(c =>
        {
            c.MakeInvulnerable(60);
            Assert(c.EndInvulnerable() && !c.IsInvulnerable, "Ended early");
            Assert(!c.EndInvulnerable(), "Nothing to end");
        });

        // Speed, measured by how far it gets in a second
        var plain = 0f;
        yield return Walk(d => plain = d);
        foreach (var multiplier in new[] {0.5f, 0f, 3f})
        {
            yield return InHook(c =>
            {
                Assert(c.SetSpeed(multiplier, 10), "The speed is set");
                AssertEquals(c.SpeedMultiplier, multiplier, "The speed");
            });
            yield return WaitFrames(5);
            var walked = 0f;
            yield return Walk(d => walked = d);
            Log($"speed x{multiplier}: {walked} in a second, {plain} without");
            AssertNear(walked, plain * multiplier, plain * 0.15f + 0.05f, $"Its way in a second at x{multiplier}");
        }

        yield return InHook(c =>
        {
            Assert(c.ResetSpeed() && !c.ResetSpeed(), "Back to its own speed, once");
            c.SetSpeed(0, 0.5f);
        });
        yield return WaitFrames(40);
        var after = 0f;
        yield return Walk(d => after = d);
        AssertNear(after, plain, plain * 0.15f, "Its way in a second after the time was over");

        // A dash, ahead, back, and never out of the exit
        yield return InHook(c =>
        {
            var from = There.DistanceTraveled;
            AssertNear(c.Dash(50), 50, 0.01f, "A dash of 50");
            AssertNear(There.DistanceTraveled, from + 50, 0.01f, "Where it is");
            AssertNear(c.Dash(-30), -30, 0.01f, "And 30 back");
            c.SetSpeed(0.5f, 5);
            c.Dash(100_000, 40);
            AssertNear(c.DistanceToExit, 40, 0.5f, "It stops before the exit");
            AssertEquals(c.Dash(10, 60), 0f, "Nearer than it may be: it stays");
            Assert(c.Dash(-100_000) < 0, "Back to the start");
        });
        yield return WaitFrames(30);
        Assert(!There.IsDestroyed, "It didn't leak");

        // What a hook without a boss gives
        There.Destroy();
        yield return WaitFor(() => BossOnMap == null, "The boss gone", 20);
        if (!InGame.instance.bridge.Simulation.GameOver)
        {
            yield return InHook(c =>
            {
                AssertEquals((c.Health, c.MaxHealth, c.HealthShare, c.Shield, c.AddShield(5), c.Heal(5), c.Dash(5)), (0f, 0f, 0f, 0f, 0f, 0f, 0f), "Without a boss");
                Assert(!c.SetSpeed(2, 1) && !c.MakeInvulnerable(1) && !c.RemoveShield() && !c.IsInvulnerable, "Nothing to do it to");
            });
        }

        yield return ToMainMenu();
        yield return AtSkulls();
    }

    /// <summary>
    /// The boss's own time of not being hurt, on top of the game's at a skull: the longer of the two counts, and both end. The game's
    /// action says that it can't be hurt also when no skull is on, which once kept a boss from ever being beaten.
    /// </summary>
    private IEnumerator AtSkulls()
    {
        yield return StartMatch(beforeStart: () => TestBossFull.ChangeModel = c =>
        {
            foreach (var bloon in c.GameModel.bloons)
            {
                if (bloon.id == "TestBossFull1") BossModels.SetSkulls(bloon, c.GameModel, [0.75f, 0.5f, 0.25f], 2);
            }
        });
        // The match before had a shield too, and a boss may have one without ever using its panel
        yield return InHook(c => c.AddShield(100));
        yield return DrawFrames();
        AssertEquals(ShieldOnScreen, 1f, "The shield's bar in the second match");
        yield return InHook(c => c.RemoveShield());

        var (safe, skull) = (0f, 0);
        foreach (var seconds in new[] {1f, 3f})
        {
            yield return GoToSkull(++skull);
            Assert(There.IsInvulnerable, $"The game keeps it from being hurt at skull {skull}");
            yield return InHook(c => c.MakeInvulnerable(seconds));
            var start = MatchFrame;
            yield return WaitForEachFrame(() => !There.IsInvulnerable, $"The time at skull {skull} over");
            safe = (MatchFrame - start) / 60f;
            AssertNear(safe, System.Math.Max(2, seconds), 0.25f, $"Seconds it couldn't be hurt at skull {skull}, with {seconds} of its own");
        }

        yield return BeatBoss();
        yield return ToMainMenu();
    }

    private IEnumerator Walk(System.Action<float> walked)
    {
        var (from, start) = (There.DistanceTraveled, MatchFrame);
        yield return WaitFrames(60);
        walked((There.DistanceTraveled - from) * 60 / (MatchFrame - start));
    }
}
