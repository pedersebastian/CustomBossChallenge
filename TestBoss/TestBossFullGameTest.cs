using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// A played match with a boss of another mod that uses more than the defaults (#391): <see cref="TestBossFull"/>'s models
/// and rounds are the match's, its look is on the map, a minion that crosses the map and leaks is its to deal with and
/// costs no lives, and it gets frames in the match and after it, until it says it is done.
/// </summary>
public class TestBossFullGameTest : BossModTest
{
    private static float DartRange(GameModel model) => model.GetTowerFromId("DartMonkey").range;

    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        try
        {
            var boss = ModContent.GetInstance<TestBossFull>();
            Assert(boss.IsRegistered, "CBC knows the boss");
            Assert(boss.IsAvailable, "It is available while the test switches it on");
            Assert(TestBossFull.MainMenus > 0, "It was told the main menu is up");
            TestBossFull.Forget();
            var gameRange = DartRange(Game.instance.model);

            // Play refuses a setup the boss says it can't play, and so does the tests' start
            var tooMany = new BossTestSetup(boss.Boss) {Tiers = TestBossFull.MaxTiers + 1};
            AssertEquals(SetupProblemOf(tooMany), $"{boss.BossName} plays at most {TestBossFull.MaxTiers} tiers", "The boss's own problem");
            var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], BossEventRounds = true};
            AssertEquals(SetupProblemOf(setup), null, "No problem with one tier");
            yield return StartBossGame(setup, dcm =>
            {
                dcm.startRules.round = 39;
                dcm.startRules.lives = dcm.startRules.maxLives = 5000;
                dcm.disableMK = true;
            });

            var bridge = InGame.instance.bridge;
            var model = bridge.Model;
            AssertEquals(TestBossFull.ModelChanges, 1, "It changed the match's model once");
            AssertEquals(DartRange(model), gameRange + TestBossFull.RangeBonus, "The match has its change");
            AssertEquals(DartRange(Game.instance.model), gameRange, "The game's own model doesn't");
            foreach (var elite in new[] {false, true})
            {
                for (var tier = 1; tier <= CbcApi.Tiers; tier++)
                {
                    var id = boss.ModelId(elite, tier);
                    Assert(model.GetBloon(id)?.leakDamage == TestBossFull.LeakDamage, $"{id} is the boss's own model");
                }
            }

            Assert(model.GetBloon(TestBossFull.Minion) != null, "The game has the minion's model");

            var round = model.roundSet.rounds[TestBossFull.OwnRound - 1];
            Assert(round.groups.Length == 1 && round.groups[0].bloon == TestBossFull.OwnRoundBloon &&
                   round.groups[0].count == TestBossFull.OwnRoundCount,
                $"Round {TestBossFull.OwnRound} is the boss's own: " +
                string.Join(", ", round.groups.Select(group => $"{group.count} {group.bloon}")));

            yield return WaitFor(() => TestBossFull.LookShown, "The boss's look on the map", 15);
            Assert(BossScreen.MapRoot()?.Find(TestBossFull.LookName) != null, "It is on the map's root");

            // Its look switches the host's effects off; they come back in full when the host is shown again, as on a host's
            // tier after its tier in a mixed setup (#419)
            Log($"{Visuals.BossPresentation.MapEffectCount} boss effects on the map");
            if (Visuals.BossPresentation.MapEffectCount > 0)
            {
                Visuals.BossPresentation.ShowMapEffects(boss.Host);
                var hostEffects = Visuals.BossPresentation.MapEffects;
                Assert(hostEffects.Length > 0 && !TestBossFull.LookShown, "The host shows its effects and no look");
                Visuals.BossPresentation.ShowMapEffects(boss.Boss);
                AssertEquals(Visuals.BossPresentation.MapEffects.Length, 0, "Its look switches them off");
                Visuals.BossPresentation.ShowMapEffects(boss.Host);
                AssertEquals(string.Join(", ", Visuals.BossPresentation.MapEffects), string.Join(", ", hostEffects),
                    "The host's are back");
                Visuals.BossPresentation.ShowMapEffects(boss.Boss);
                yield return WaitFor(() => TestBossFull.LookShown, "Its look back on the map", 15);
            }

            // Before any round, so the minions are all that can cost lives
            var lives = InGame.instance.GetHealth();
            bridge.SetFastForward(true);
            InGame.instance.SpawnBloons(TestBossFull.Minion, 3, 5);
            yield return WaitFor(() => TestBossFull.Leaks >= 3, "The minions crossing the map and leaking", 90);
            yield return new UnityEngine.WaitForSecondsRealtime(1);
            AssertEquals(InGame.instance.GetHealth(), lives, "Leaks the boss dealt with cost no lives");

            yield return WaitForTier(1);
            Assert(BossOnMap!.bloonModel.id == boss.ModelId(false, 1), "Its tier 1 is on the map");
            Assert(TestBossFull.FramesInMatch > 0, "It had frames in the match");
            AssertEquals(TestBossFull.FramesAfterMatch, 0, "None after it, while it goes on");
            AssertEquals(HookCalls(boss, nameof(boss.OnSpawn)), 1, "The hooks are counted");
            Assert(HookCalls(boss, nameof(boss.OnUpdate)) >= TestBossFull.FramesInMatch, "Every frame too");
            AssertEquals(TestBossFull.Spawned, 1, "Its tier spawned once");

            // SpawnOwned (#447): two minions put on the track ahead of the boss are the boss's to deal with like the others
            AssertEquals(TestBossFull.PlacedAhead, 2, "SpawnOwned put two minions on the track");
            yield return WaitFor(() => TestBossFull.Leaks >= 5, "The minions SpawnOwned put on the track leaking", 90);

            // What it saves comes back after Retry Last Round
            string? saved = null;
            yield return RetryLastRound(() => saved = SavedBossState(boss));
            AssertNotNull(saved, "Its state is saved with the round");
            AssertEquals(TestBossFull.Resumed, saved, "The retried round gives it back");
            AssertEquals(TestBossFull.FramesAfterMatch, 0, "A retry is no end of its frames");
            // A version that knows no mod bosses leaves a game with one alone (#418)
            Assert(System.IO.File.ReadAllText(CustomBossRetries.Store.FilePath)
                    .Contains($"\"Version\": {Persistence.ContinueStore.ModBossVersion}"),
                "A game with a mod boss is saved as version 4");

            yield return ToMainMenu();
            AssertEquals(DartRange(Game.instance.model), gameRange, "Nor after the match");
            yield return WaitFor(() => TestBossFull.FramesAfterMatch > TestBossFull.LingerFrames, "Frames after the match", 20);
            yield return new UnityEngine.WaitForSecondsRealtime(1);
            AssertEquals(TestBossFull.FramesAfterMatch, TestBossFull.LingerFrames + 1, "And no more once it says it is done");
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }
}
