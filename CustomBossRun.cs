using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge;

/// <summary>
/// Keeps the statistics of the custom game being played (#72), for the victory and defeat screens. They are saved with
/// each round's snapshot, see <see cref="CustomBossRetries"/>.
/// </summary>
public static class CustomBossRun
{
    private static RunStats stats = RunStats.Empty;

    /// <summary>Apart from the rest, as it changes every frame</summary>
    private static double seconds;

    public static RunStats Stats => stats with {Seconds = seconds};

    /// <summary>A game starts over, or goes on from what was saved; null when a version that kept none saved it</summary>
    internal static void Set(RunStats? saved)
    {
        stats = saved ?? RunStats.Empty;
        seconds = stats.Seconds;
    }

    /// <summary>Right before a free retry loads a round</summary>
    internal static void Retry(RunStats? saved) => Set(Stats.RetriedFrom(saved));

    internal static void Arrived(int tier)
    {
        // A boss the game puts back with a saved round is in that round's statistics already, which keeps its arrival. Not
        // told by CustomBossState.Resuming: that is still on when a boss comes as the first round after a retry starts
        if (CustomBossState.IsActive) stats = stats.Arrived(tier, Api.BossRounds.Current);
    }

    internal static void Beaten(int tier)
    {
        if (InGame.instance?.bridge is { } bridge) stats = stats.Beaten(tier, Api.BossRounds.Current, (int) bridge.GetHealth());
    }

    /// <summary>Called every frame: counts the time played, not while the game is paused (its time scale is 0) or over</summary>
    internal static void Update()
    {
        if (Time.timeScale <= 0 || InGame.instance?.bridge?.Simulation is not { } sim || !CustomBossState.IsActive) return;
        if (!sim.gameWon && !sim.GameOver) seconds += FrameTime.Played(Time.unscaledDeltaTime);
    }
}
