using HarmonyLib;
using Il2CppAssets.Scripts.Simulation;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Fast forward plays faster in tests than the players' 3 times, so the games tests play through take less time
/// (<see cref="TestSuite.FastForward"/>). The simulation runs the same steps, only more of them per second: a test
/// that passes at 3 times passes faster.
/// <br/>
/// The game sets <see cref="Time.timeScale"/> to its own fast forward speed in <see cref="TimeManager.Update"/> every
/// frame, and its constant for that speed is compiled into the game, so the speed is set again right after. The patch
/// is only made when the first test starts: players' games never have it.
/// </summary>
public static class TestSpeed
{
    private static bool patched;

    /// <summary>
    /// The fast forward speed while a test runs, or null for the game's own
    /// </summary>
    public static float? FastForward { get; private set; }

    public static void Start(double speed)
    {
        if (!patched)
        {
            patched = true;
            new HarmonyLib.Harmony("CustomBossChallenge.Tests.TestSpeed").Patch(AccessTools.Method(typeof(TimeManager), nameof(TimeManager.Update)),
                postfix: new HarmonyMethod(typeof(TestSpeed), nameof(AfterUpdate)));
        }

        FastForward = (float) speed;
    }

    public static void Stop() => FastForward = null;

    private static void AfterUpdate()
    {
        if (FastForward is { } speed && TimeManager.FastForwardActive && Time.timeScale > 0) Time.timeScale = speed;
    }
}
