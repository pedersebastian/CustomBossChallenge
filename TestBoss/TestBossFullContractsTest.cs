using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// What the docs of the boss API promise, played through a real <see cref="CustomBossChallenge.Api.ModCustomBoss"/> of another
/// mod and counted by the boss itself, not by CBC (a hook CBC counted as called may have thrown, or been the empty default):
/// <c>OnSkull</c>, <c>OnTick</c> with a frame that never goes back and a <c>BossTimer</c>, a timed <c>Freeze</c> and
/// <c>LockSelling</c> that the tower really shows and that are over when their time is, <c>AddDamageModifierForTag</c> that
/// is safe to call twice, <c>OnMatchEnd</c> before the next <c>OnMatchStart</c> of a retry and a continued game, the same
/// seed and draw in all of them, and <c>OnSpawn</c> (not for a continued game with the boss on the map) and <c>OnTierDefeated</c>. Found by writing a boss mod from the docs
/// (Frostbite): the scenarios are its.
/// </summary>
public class TestBossFullContractsTest : BossModTest
{
    /// <summary>The starts and ends of matches the boss was told, in order</summary>
    private static string Matches() => string.Join(",", TestBossFull.Events.Where(e => e is "start" or "end"));

    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        try
        {
            var boss = ModContent.GetInstance<TestBossFull>();
            Assert(boss.IsRegistered, "CBC knows the boss");
            TestBossFull.Forget();

            var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 5000};
            yield return StartBossGame(setup, dcm => dcm.disableMK = true);
            AssertEquals(string.Join(",", TestBossFull.Events), "start", "The match start came first");

            // AddDamageModifierForTag changed the dart monkey's projectiles once, and calling it again changed nothing
            Assert(TestBossFull.ModifiedFirst > 0, $"The first call changed projectiles ({TestBossFull.ModifiedFirst})");
            AssertEquals(TestBossFull.ModifiedSecond, 0, $"The second call left them as they were (first {TestBossFull.ModifiedFirst}, has it: {TestBossFull.DartHasModifier})");
            Assert(TestBossFull.DartHasModifier, "HasDamageModifier says the dart monkey has it");

            var bridge = InGame.instance.bridge;
            // A tower that reaches the whole map but hurts the boss slowly: it goes past its skulls one at a time, and lives
            // through them
            var dart = bridge.Model.GetTowerFromId("DartMonkey");
            MakeStrong(dart);
            foreach (var weapon in dart.GetAttackModels().SelectMany(attack => attack.weapons))
            {
                weapon.rate = 1;
                // Twice this, with the modifier the boss gives it
                weapon.projectile.GetDamageModel().damage = 75;
            }

            CreateTowerAt(bridge, Vector2.zero, dart, costOverride: 0);
            bridge.SetFastForward(true);
            yield return WaitForTier(1);
            AssertEquals(TestBossFull.Events.Last(), "spawn1", "The tier's spawn is told, after the match start");

            // A skull freezes the towers and locks their selling: the game's own tower says so, and then says it is over
            yield return WaitFor(() => TestBossFull.SkullNumbers.Count >= 1, "The boss going past a skull", 150);
            var skullFrames = 0;
            yield return WaitForEachFrame(() => ++skullFrames > 2, "A few frames after the skull", 10);
            var tower = TestBossFull.TouchedTowers.FirstOrDefault();
            AssertNotNull(tower, "The skull's hook found a tower near the boss");
            Assert(TestBossFull.FrozenAtSkull >= 1 && TestBossFull.LockedAtSkull >= 1, "Freeze and LockSelling said yes");
            Assert(tower!.IsAttackingDisabled, "The tower can't attack while it is frozen");
            Assert(tower.IsSellingBlocked, "The tower can't be sold while it is locked");
            var pops = tower.pops;
            yield return new WaitForSecondsRealtime(1);
            if (tower.IsAttackingDisabled) AssertEquals(tower.pops, pops, "A frozen tower popped nothing");
            yield return WaitFor(() => !tower.IsAttackingDisabled && !tower.IsSellingBlocked,
                "The freeze and the lock running out", 60);

            Assert(TestBossFull.Ticks > 0 && !TestBossFull.FrameWentBack, "The frame of the ticks never went back");
            Assert(TestBossFull.TimerFires >= 1, $"The boss's BossTimer fired ({TestBossFull.TimerFires})");

            // A retry: the match ends before the new one starts, with the same seed and draw and the state given back
            var first = TestBossFull.Draws[0];
            yield return WaitFor(() => HasSavedGame, "A round saved", 60);
            string? saved = null;
            yield return RetryLastRound(() => saved = SavedBossState(boss));
            AssertEquals(Matches(), "start,end,start", "The match ended before the retry's started");
            AssertEquals(TestBossFull.Draws.Count, 2, "The retry is a second match start");
            AssertEquals(TestBossFull.Draws[1], first, "The same seed and the same draw after a retry");
            AssertEquals(TestBossFull.ResumedStates[1], saved, "The state it saved came back");
            yield return WaitFor(() => TestBossFull.HeldAtStart.Count >= 2, "The retried round's towers at its start", 10);
            AssertEquals(TestBossFull.HeldAtStart[1], 0, "No tower in the retried round is frozen or locked from the last match");

            // A continued game: the same
            yield return ToMainMenu();
            yield return WaitFor(() => HasSavedGame, "The game saved", 20);
            yield return ContinueSavedGame();
            AssertEquals(Matches(), "start,end,start,end,start", "The match ended before the continued game's started");
            AssertEquals(TestBossFull.Draws.Count, 3, "The continued game is a third match start");
            AssertEquals(TestBossFull.Draws[2], first, "The same seed and the same draw after a continue");
            AssertNotNull(TestBossFull.ResumedStates[2], "The state came back in a continued game");

            // The tier is over before the match is, and the match ends last. A continued game has the boss on the map
            // already, so OnSpawn doesn't come for it (the docs say so), and OnTierDefeated does
            yield return PlayToVictory();
            var lastMatch = string.Join(",", TestBossFull.Events).Split(["start"], System.StringSplitOptions.None).Last();
            Assert(lastMatch.Contains("defeated1"), "OnTierDefeated came in the continued game: " + lastMatch);
            Assert(!lastMatch.Contains("spawn1"), "No OnSpawn for a boss that was on the map already: " + lastMatch);
            yield return ToMainMenu();
            AssertEquals(TestBossFull.Events.Last(), "end", "The match ended last");
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }
}
