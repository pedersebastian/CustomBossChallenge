using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Utils;

namespace CustomBossChallenge;

/// <summary>
/// Snapshots of a custom game taken at the end of every round, for the defeat screen's free retries and for
/// continuing the game after it was closed. Custom games never write map saves, so the snapshots are kept in memory
/// and in the mod's own <see cref="ContinueStore"/>; the player's own Boss Challenge saves stay untouched.
/// </summary>
public static class CustomBossRetries
{
    public const string SaveId = "CustomBossChallenge-Retry";

    /// <summary>
    /// Where the snapshots are written to; tests point it at a temporary file
    /// </summary>
    public static ContinueStore Store { get; set; } = ContinueStore.Default;

    /// <summary>The store to go back to after a game that must not take the place of the player's own unfinished one</summary>
    private static ContinueStore? ownStore;

    /// <summary>The next game keeps its rounds in a file of its own, until the main menu: <c>boss play</c> of the console</summary>
    internal static void UseStoreForOneGame(ContinueStore store)
    {
        ownStore ??= Store;
        Store = store;
    }

    /// <summary>At the main menu: the player's own unfinished game is the one to continue again</summary>
    internal static void UseOwnStore()
    {
        if (ownStore != null) Store = ownStore;
        ownStore = null;
    }

    /// <summary>
    /// Snapshots by the round they resume on, as the player counts rounds, with the tiers defeated by then and their
    /// JSON for the store
    /// </summary>
    private static readonly Dictionary<int, (MapSaveDataModel Save, RoundSnapshot Snapshot)> Saves = new();

    /// <summary>
    /// Tests only: the next snapshot can't be written, as when the game's JSON library fails on a map save
    /// </summary>
    internal static bool FailNextSnapshot { get; set; }

    public static void OnRoundEnd(InGame game, int highestCompletedRound)
    {
        // The round the last tier is defeated on ends after the win, which leaves nothing to retry or continue
        if (CustomBossState.AllTiersDefeated) return;
        Snapshot(game, highestCompletedRound);
    }

    /// <summary>
    /// The first round played has no round before it to take a snapshot after, so it gets one as it starts, with the
    /// towers placed before it; Retry Last Round then works when it is lost too (#231)
    /// </summary>
    public static void OnRoundStarting(InGame game)
    {
        if (Saves.Count > 0 || CustomBossState.AllTiersDefeated || game.bridge == null) return;
        // The round before it counts as completed, so the snapshot resumes on the round about to start
        Snapshot(game, game.bridge.GetCurrentRound() - 1);
    }

    private static void Snapshot(InGame game, int highestCompletedRound)
    {
        var options = CustomBossState.ActiveOptions;
        // Without what a boss froze and locked: the saved round has no table of those to put them back with (#477)
        var save = Api.BossTowerEffects.WithoutEffects(() =>
            Api.BossBody.WithoutTimed(() => game.CreateCurrentMapSave(highestCompletedRound, SaveId)));
        if (options == null || save == null) return;

        string json;
        try
        {
            if (FailNextSnapshot)
            {
                FailNextSnapshot = false;
                throw new InvalidOperationException("test");
            }
            json = MapSaveJson.Serialize(save);
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Could not save round {save.round} of the custom game: {e.Message}");
            json = "";
        }
        Saves[save.round] = (save, new RoundSnapshot(save.round, CustomBossState.HighestDefeatedTier, json,
            Api.BossHooks.SnapshotStates(), CustomBossRun.Stats));

        var spawnRounds = options.EffectiveSpawnRounds;
        foreach (var round in Saves.Keys.Where(r => !TierMath.KeepSnapshot(spawnRounds, save.round, r, Saves.Keys)).ToList())
        {
            Saves.Remove(round);
        }

        Persist(options);
    }

    /// <summary>
    /// Writes the snapshots to the store, so the game can be continued after it was closed
    /// </summary>
    private static void Persist(BossOptions options)
    {
        var dcm = InGameData.CurrentGame?.dcModel;
        if (dcm == null) return;

        // A round whose map save couldn't be written as JSON can still be retried in this session, but isn't in the
        // file; the rounds before and after it are, so one failed round doesn't stop saving for good (#112)
        var written = Saves.Values.Select(entry => entry.Snapshot).Where(snapshot => snapshot.Json != "").ToList();
        if (written.Count == 0) return;

        try
        {
            Store.Save(options, dcm, written);
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Could not write the custom game to {Store.FilePath}: {e.Message}");
        }
    }

    /// <summary>
    /// Takes the snapshots of a continued game back, for its retries
    /// </summary>
    public static void Restore(ContinueGame game)
    {
        Saves.Clear();
        foreach (var (snapshot, save) in game.Snapshots)
        {
            Saves[snapshot.Round] = (save, snapshot);
        }
    }

    /// <summary>
    /// The snapshot that replays <paramref name="lostRound"/>
    /// </summary>
    public static bool HasLastRound(int lostRound) => Saves.ContainsKey(lostRound);

    /// <summary>
    /// The round the tier being played on <paramref name="lostRound"/> arrived on, or the last one before it with a snapshot;
    /// null when there is none or it is the lost round itself, which Retry Last Round already covers
    /// </summary>
    public static int? CheckpointRound(int[] spawnRounds, int lostRound) =>
        TierMath.CheckpointSnapshot(spawnRounds, lostRound, Saves.Keys);

    public static MapSaveDataModel? SaveFor(int round) => Saves.TryGetValue(round, out var entry) ? entry.Save : null;

    /// <summary>
    /// Loads the snapshot for <paramref name="round"/> into the running game, free of charge
    /// </summary>
    public static void RetryFrom(int round, bool isRetryLastRound)
    {
        if (!Saves.TryGetValue(round, out var entry) || InGame.instance?.bridge == null) return;

        ModHelper.Msg<CustomBossChallenge>($"Retrying from round {round} for free");
        CustomBossState.ResumeWith(entry.Snapshot.DefeatedTiers, entry.Snapshot.BossStates);
        CustomBossRun.Retry(entry.Snapshot.Stats);
        // The file says so too, or a game closed right after the retry would forget it
        Saves[round] = (entry.Save, entry.Snapshot with {Stats = CustomBossRun.Stats});
        if (CustomBossState.ActiveOptions is { } options) Persist(options);
        InGame.instance.bridge.ContinueFromCheckpoint(entry.Save, new KonFuze(0), isRetryLastRound, false);
    }

    public static void Clear() => Saves.Clear();

    /// <summary>
    /// The game is over for good (won) or replaced by a new one: nothing is left to continue
    /// </summary>
    public static void Forget()
    {
        Saves.Clear();
        try
        {
            Store.Delete();
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Could not delete {Store.FilePath}: {e.Message}");
        }
    }
}
