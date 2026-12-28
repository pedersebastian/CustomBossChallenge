using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api.Testing;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// <c>OnRoundStart</c> is called once for each round, with the boss that comes with it, and again for one that is played again; the
/// ability <c>EachRound</c> only while a boss is on the map, and not in the round it comes
/// </summary>
public class TestBossRoundsTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        var done = new List<int>();
        TestBossFull.Forget();
        TestBossFull.AddAbilities = abilities => abilities.EachRound(c => done.Add(c.Round));
        yield return StartBossGame(new BossTestSetup(Boss.Boss)
            {Tiers = 1, SpawnRounds = [5], FirstRound = 3, Lives = 50000, BossHealth = 10, BossSpeed = 0.1f}, dcm => dcm.disableMK = true);
        yield return PlayRound(true);
        yield return PlayRound(true);
        yield return WaitForTier(1);
        yield return WaitFrames(5);
        AssertEquals(Seen(), "3:0 4:0 5:1", "The rounds up to the boss");
        AssertEquals(done.Count, 0, "Not in the round it comes");
        yield return PlayRound(true);
        yield return PlayRound(true);
        yield return NextRound(6);
        AssertEquals(Seen(), "3:0 4:0 5:1 6:1 7:1 8:1", "The rounds with it");
        AssertEquals(string.Join(",", done), "6,7,8", "Each round with the boss there");

        // The round that is played again begins again
        TestBossFull.RoundsStarted.Clear();
        done.Clear();
        yield return RetryLastRound();
        yield return NextRound(1);
        AssertEquals((Seen(), string.Join(",", done)), ("8:1", "8"), "After a retry");

        yield return BeatBoss();
        yield return ToMainMenu();
    }

    /// <summary>The next round begins a moment after the last one is over</summary>
    private IEnumerator NextRound(int seen)
    {
        yield return WaitFor(() =>
        {
            StartRound();
            return TestBossFull.RoundsStarted.Count >= seen;
        }, "The round begins", 10);
        yield return WaitFrames(5);
    }

    private static string Seen() => string.Join(" ", TestBossFull.RoundsStarted.Select(round => $"{round.Round}:{round.Tier}"));
}
