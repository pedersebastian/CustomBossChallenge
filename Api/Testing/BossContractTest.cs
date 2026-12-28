using System;
using System.Collections;
using System.Linq;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api.Testing;

/// <summary>
/// A ready-made test that a boss works: it is added, has its models, and a tier of it is played through the things that boss
/// mods most often get wrong: its skulls, a round that is retried, a game that is continued, and a victory. It fails when a hook
/// throws, when a match isn't ended before the next one starts, and when what <see cref="ModCustomBoss.SaveState"/> gave
/// doesn't come back. A test class of your own is all it takes:
/// <code>
/// public class MyBossModContractTest : BossContractTest
/// {
///     protected override ModCustomBoss Boss => ModContent.GetInstance&lt;MyBoss>();
/// }
/// </code>
/// It takes about half a minute. Since CBC 2.19.0.
/// </summary>
public abstract class BossContractTest : BossModTest
{
    /// <summary>The boss to test</summary>
    protected abstract ModCustomBoss Boss { get; }

    /// <summary>Whether it is the Elite boss that is played; give that a test class of its own</summary>
    protected virtual bool Elite => false;

    /// <summary>The tier that is played, 1 to 10</summary>
    protected virtual int Tier => 1;

    /// <summary>
    /// Whether <see cref="ModCustomBoss.MinCbcVersion"/> has to be as new as everything in the API that the mod uses. Off for a mod that
    /// asks <see cref="CbcApi.CbcVersion"/> itself before it uses something newer.
    /// </summary>
    protected virtual bool ChecksMinCbcVersion => true;

    protected override IEnumerator Run()
    {
        var boss = Boss;
        Assert(boss.IsRegistered, boss.RegistrationProblem ?? "Custom Boss Challenge added the boss");
        Assert(boss.IsAvailable, "The boss can be chosen: IsAvailable says no");
        if (ChecksMinCbcVersion && ApiUse.Problem(boss.GetType().Assembly, boss.MinCbcVersion, ApiUse.Members) is { } tooOld) Fail(tooOld);

        foreach (var elite in new[] {false, true})
        {
            if (Visuals.BodyModels.Problem(boss.Boss, elite) is { } wrong) Fail($"{(elite ? nameof(boss.EliteBodyModel) : nameof(boss.BodyModel))} can't be shown. {wrong}");
        }

        foreach (var elite in new[] {false, true})
        for (var tier = 1; tier <= 10; tier++)
        {
            if (Visuals.BossMusic.Problem(boss, elite, tier) is { } wrong) Fail(wrong);
        }

        // The test puts the tier on the map itself, long before the rounds the tiers would come on
        var setup = new BossTestSetup(boss.Boss)
        {
            Elite = Elite, Tiers = Tier, SpawnRounds = Enumerable.Range(0, Tier).Select(i => 100 + i).ToArray(), FirstRound = 39, Lives = 50000,
            BossHealth = 0.2f, BossSpeed = 0.3f
        };
        AssertEquals(SetupProblemOf(setup), null, "A game with the boss can be played");
        yield return StartBossGame(setup, dcm => dcm.disableMK = true);
        CheckModels(boss);
        AssertEquals(HookCalls(boss, nameof(boss.OnMatchStart)), 1, "OnMatchStart in a new game");

        // Its skulls, one at a time
        yield return SpawnTier(Tier);
        AssertEquals(HookCalls(boss, nameof(boss.OnSpawn)), 1, "OnSpawn");
        yield return WaitFrames(120);
        var skulls = ModCustomBoss.SkullsOf(BossOnMap!.bloonModel)?.Length ?? 0;
        for (var skull = 1; skull <= skulls && BossOnMap != null; skull++)
        {
            yield return GoToSkull(skull);
            AssertEquals(HookCalls(boss, nameof(boss.OnSkull)), skull, $"OnSkull at skull {skull}");
            yield return WaitFrames(60);
        }

        // A round is saved with the boss on the map, and retried. There are no towers, and a boss may never stop sending bloons.
        yield return PlayRound(clearBloons: true);
        string? saved = null;
        yield return RetryLastRound(() => saved = SavedBossState(boss));
        AssertEquals((HookCalls(boss, nameof(boss.OnMatchStart)), HookCalls(boss, nameof(boss.OnMatchEnd))), (2, 1),
            "OnMatchStart and OnMatchEnd after a retry");
        AssertEquals(BossHooks.ResumedStateOf(boss.Boss), saved, "ResumedState after a retry is what SaveState gave");

        // The game is left and continued
        yield return ToMainMenu();
        yield return WaitFor(() => HookCalls(boss, nameof(boss.OnMatchEnd)) == 2, "OnMatchEnd when the game is left", 10);
        saved = SavedBossState(boss);
        yield return ContinueSavedGame();
        AssertEquals(HookCalls(boss, nameof(boss.OnMatchStart)), 3, "OnMatchStart in a continued game");
        AssertEquals(BossHooks.ResumedStateOf(boss.Boss), saved, "ResumedState in a continued game is what SaveState gave");

        // Now, before it gets to the exit: a high tier has more health than a tower takes in time
        yield return BeatBoss();
        yield return PlayToVictory();
        Assert(HookCalls(boss, nameof(boss.OnTierDefeated)) >= 1, "OnTierDefeated when it was beaten");
        yield return ToMainMenu();
        AssertEquals(HookCalls(boss, nameof(boss.OnMatchEnd)), 3, "OnMatchEnd after the victory");
    }

    private void CheckModels(ModCustomBoss boss)
    {
        var game = InGame.instance.bridge.Model;
        foreach (var elite in new[] {false, true})
        {
            for (var tier = 1; tier <= CbcApi.Tiers; tier++)
            {
                var id = boss.ModelId(elite, tier);
                var model = game.bloons.FirstOrDefault(bloon => bloon.id == id);
                if (model == null) Fail($"The game has no model {id}");
                Assert(model!.name == id && model._name == id, $"{id} is called {model.name} and {model._name} in the game's other two fields: set id, name and _name");
                Assert(model.isBoss, $"{id} isn't a boss: isBoss is off");
                Assert(model.maxHealth > 0 && model.speed > 0, $"{id} has {model.maxHealth} health and the speed {model.speed}");
                Assert(Math.Abs(model.speedFrames - model.speed / BossTimer.FramesPerSecond) < 0.01f,
                    $"{id}'s speedFrames is {model.speedFrames} with the speed {model.speed}: use BossModels.SetSpeed, which sets both");
            }
        }

        if (boss.RoundSetJson is { } rounds)
        {
            var missing = Config.ChimpsRoundSet.Parse(rounds).SelectMany(round => round.Groups.Select(group => (round.Number, group.Bloon)))
                .FirstOrDefault(group => !game.bloons.Any(bloon => bloon.id == group.Bloon));
            Assert(missing.Bloon == null, $"Round {missing.Number} of RoundSetJson has {missing.Bloon}, which the game has no model of");
        }

        foreach (var id in boss.OwnedBloonIds) Assert(game.bloons.Any(bloon => bloon.id == id), $"OwnedBloonIds has {id}, which the game has no model of");
    }
}
