using System;
using System.Diagnostics;
using System.Threading;

namespace CustomBossChallenge.Api.Testing;

/// <summary>
/// Ends a headless run whose game has stopped answering (#482). A test's time limits are checked between frames, so a frame
/// that never ends (the strong test tower on Ravine, a flood of bloons at 0 fps) hangs the run for good, with nothing in
/// the log. Every step of a test is a heartbeat; when none comes for <see cref="LimitSeconds"/> the watchdog logs what the
/// test was doing and ends the game, so the run reports a crash and the next language or test goes on.
/// Only in a batch-mode game (what <c>Run-InGameTests.ps1</c> starts), or when <c>CBC_WATCHDOG_SECONDS</c> is set; 0 turns it off.
/// </summary>
internal static class TestWatchdog
{
    internal const string Variable = "CBC_WATCHDOG_SECONDS";
    internal const int DefaultSeconds = 180;

    private static long beat = Stopwatch.GetTimestamp();
    private static string doing = "";
    private static volatile int generation;

    /// <summary>How long the main thread may go without a step; 0 when the watchdog is off</summary>
    internal static int LimitSeconds
    {
        get
        {
            var set = Environment.GetEnvironmentVariable(Variable);
            if (int.TryParse(set, out var seconds)) return Math.Max(0, seconds);
            return UnityEngine.Application.isBatchMode ? DefaultSeconds : 0;
        }
    }

    /// <summary>A test starts: the watchdog keeps watch until <see cref="Stop"/></summary>
    internal static void Start(string test)
    {
        var limit = LimitSeconds;
        Beat(test);
        if (limit <= 0) return;

        var mine = ++generation;
        new Thread(() => Watch(mine, limit)) {IsBackground = true, Name = "CBC test watchdog"}.Start();
    }

    /// <summary>A step of the test went by: the game is answering</summary>
    internal static void Beat(string? what = null)
    {
        if (what != null) doing = what;
        Interlocked.Exchange(ref beat, Stopwatch.GetTimestamp());
    }

    /// <summary>The test is over</summary>
    internal static void Stop() => generation++;

    private static void Watch(int mine, int limit)
    {
        while (generation == mine)
        {
            Thread.Sleep(2000);
            if (generation != mine) return;
            var silent = (Stopwatch.GetTimestamp() - Interlocked.Read(ref beat)) / (double) Stopwatch.Frequency;
            if (silent < limit) continue;

            MelonLoader.MelonLogger.Error($"[watchdog] The game has not answered for {silent:0} s (limit {limit} s) during {doing}: " +
                                          "ending it so the run goes on. A frame that never ends hangs the game; the log above says what the test did last.");
            Process.GetCurrentProcess().Kill();
        }
    }
}
