using System;
using System.Collections;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>For the tests of what a boss can do from its hooks: a match with the full test boss, and a way into its OnTick</summary>
public abstract class ToolkitTestBase : BossModTest
{
    protected static TestBossFull Boss => ModContent.GetInstance<TestBossFull>();

    /// <summary>The boss as it is on the map; the test fails without it</summary>
    protected Bloon There => AssertNotNull(BossOnMap, "The boss is on the map")!;

    /// <summary>Does something in the test boss's next OnTick</summary>
    protected IEnumerator InHook(Action<BossContext> act) => InHook(Boss, act);

    /// <summary>A match with tier 1 on the map, that walks slowly and has 20 000 health or so</summary>
    protected IEnumerator StartMatch(float health = 10, Action? beforeStart = null, int tiers = 1)
    {
        TestBossFull.Forget();
        beforeStart?.Invoke();
        var setup = new BossTestSetup(Boss.Boss)
            {Tiers = tiers, SpawnRounds = tiers == 1 ? [40] : null, FirstRound = 39, Lives = 50000, BossHealth = health, BossSpeed = 0.5f};
        yield return StartBossGame(setup, dcm => dcm.disableMK = true);
        yield return WaitForTier(1);
        InGame.instance.bridge.SetFastForward(false);
        // The game counts a boss's first frames as its arrival
        yield return WaitFrames(200);
    }

    protected sealed override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        try
        {
            yield return RunWithBoss();
        }
        finally
        {
            TestBossFull.Forget();
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }

    protected abstract IEnumerator RunWithBoss();

    protected void AssertNear(float value, float expected, float within, string what) =>
        Assert(Math.Abs(value - expected) <= within, $"{what}: {value}, expected {expected} within {within}");

    /// <summary>Plays a round to its end, where the game is saved</summary>
    protected IEnumerator SaveRound()
    {
        Assert(!HasSavedGame || SavedRound > 0, "Nothing is saved of this game yet");
        var before = SavedRound;
        yield return PlayRound();
        yield return WaitFor(() => SavedRound > before, "The round saved", 5);
    }

    private static int SavedRound => CustomBossRetries.Store.TryLoad()?.Latest.Snapshot.Round ?? 0;
}
