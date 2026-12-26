using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity.UI_New;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Creator;

/// <summary>
/// Starts a custom Boss Challenge from a Boss Creator setup
/// </summary>
public static class BossGameLauncher
{
    /// <summary>
    /// Sets up the game data for a custom Boss Challenge. Ranked is always off.
    /// </summary>
    public static InGameData BuildInGameData(DailyChallengeModel editorDcm, BossOptions options)
    {
        var dcm = CustomBossState.Prepare(editorDcm, options);

        InGameData.CreateNewInstance();
        var data = InGameData.Editable;
        data.selectedMap = dcm.map;
        data.selectedMode = dcm.mode;
        data.selectedDifficulty = dcm.difficulty;
        // With a different boss per tier the game starts as the first tier's boss; MixedBosses switches it per tier
        var (boss, elite) = options.BossOf(1);
        // The game's boss data only knows its own bosses: a mod boss starts as the one it is made from, and
        // MixedBosses gives the game its own type before it spawns (#25)
        data.SetupBossChallenge("", BossList.Host(boss), elite, false, dcm, LeaderboardScoringType.GameTime);
        return data;
    }

    /// <summary>
    /// The options a new game is played with: Random tiers get their boss here, once, so a restart, a retry and
    /// continuing the game later all have the same bosses
    /// </summary>
    /// <param name="mode">The game mode, which a boss mod may refuse: Random leaves out one that does (#405)</param>
    public static BossOptions Resolve(BossOptions options, string? mode = null)
    {
        if (!options.Mixed) return options;
        var resolved = options.ResolveRandom(new System.Random(),
            candidate => Api.BossApi.ProblemOf(candidate, mode) == null);
        ModHelper.Msg<CustomBossChallenge>(
            $"Bosses per tier: {string.Join(", ", Enumerable.Range(1, resolved.Tiers).Select(resolved.BossId))}");
        return resolved;
    }

    /// <summary>
    /// Leaves the Boss Creator and loads the custom game
    /// </summary>
    /// <param name="setup">
    /// The Boss Creator's setup the game is played from, when <paramref name="options"/> are the bosses an earlier game
    /// picked for it (#270)
    /// </param>
    /// <returns>
    /// Why the game wasn't started, or null: a boss mod's problem with the bosses Random picked, when no draw avoids it
    /// </returns>
    public static string? Launch(DailyChallengeModel editorDcm, BossOptions options, BossOptions? setup = null)
    {
        var resolved = Resolve(options, editorDcm.mode);
        if (Api.BossApi.ProblemOf(resolved, editorDcm.mode) is { } problem) return problem;
        LastGame.Remember(setup ?? options, resolved, editorDcm);
        BossMode.Exit();
        BuildInGameData(editorDcm, resolved);
        UI.instance.LoadGame(null, null, null, false, false);
        return null;
    }

    /// <summary>
    /// Loads a custom game saved by <see cref="CustomBossRetries"/> where it was left, with its retries
    /// </summary>
    public static void Continue(ContinueGame game)
    {
        // Continue.json has the challenge as the game plays it; the code copied after the game is made from the setup's
        // own, like after Play (#326)
        LastGame.Remember(null, game.Options, ConfigApplier.Unprepare(game.Dcm));
        BossMode.Exit();
        BuildInGameData(game.Dcm, game.Options);

        // Setting up the game forgets the retries and defeated tiers, so they come back after it
        var (latest, save) = game.Latest;
        CustomBossRetries.Restore(game);
        CustomBossState.ResumeWith(latest.DefeatedTiers, latest.BossStates);
        CustomBossRun.Set(RunStats.Continued(latest.Stats, game.Snapshots.Select(entry => entry.Snapshot.Stats)));
        ModHelper.Msg<CustomBossChallenge>($"Continuing the custom game on round {latest.Round}");
        UI.instance.LoadGame(null, null, save, false, false);
    }
}
