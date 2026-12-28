using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Models.Profile;
using Il2CppAssets.Scripts.Models.ServerEvents;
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

    /// <summary>Tests only: the game can't make the next map save</summary>
    internal static bool FailNextMapSave { get; set; }

    /// <summary>The game as it was last written to the store, for the time played after that</summary>
    private static (BossOptions Options, DailyChallengeModel Dcm)? lastWritten;

    /// <summary>How many times in a row the store couldn't be written</summary>
    private static int failedWrites;

    /// <summary>The player was told, once a match, that the game isn't being saved</summary>
    private static bool toldNotSaved;

    public static void OnRoundEnd(InGame game, int highestCompletedRound)
    {
        // The round the last tier is defeated on ends after the win, which leaves nothing to retry or continue
        if (CustomBossState.AllTiersDefeated) return;
        TrySnapshot(game, highestCompletedRound);
    }

    /// <summary>
    /// The first round played has no round before it to take a snapshot after, so it gets one as it starts, with the
    /// towers placed before it; Retry Last Round then works when it is lost too (#231)
    /// </summary>
    public static void OnRoundStarting(InGame game)
    {
        if (Saves.Count > 0 || CustomBossState.AllTiersDefeated || game.bridge == null) return;
        // The round before it counts as completed, so the snapshot resumes on the round about to start
        TrySnapshot(game, game.bridge.GetCurrentRound() - 1);
    }

    /// <summary>
    /// Runs inside the game's own start and end of a round, which must go on when the snapshot can't be taken
    /// </summary>
    private static void TrySnapshot(InGame game, int highestCompletedRound)
    {
        try
        {
            Snapshot(game, highestCompletedRound);
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Could not save the custom game after round {highestCompletedRound + 1}: {e}");
        }
    }

    private static void Snapshot(InGame game, int highestCompletedRound)
    {
        var options = CustomBossState.ActiveOptions;
        // Without what a boss froze and locked: the saved round has no table of those to put them back with (#477)
        var save = Api.BossTowerEffects.WithoutEffects(() => Api.BossBody.WithoutTimed(() =>
        {
            if (FailNextMapSave)
            {
                FailNextMapSave = false;
                throw new InvalidOperationException("test");
            }
            return game.CreateCurrentMapSave(highestCompletedRound, SaveId);
        }));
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
        // Once can be another program reading the file just then, and the next round makes up for it
        if (failedWrites < 2 || toldNotSaved) return;
        toldNotSaved = true;
        Visuals.Announcer.Show(LanguageText.WrittenText(Texts.GameNotSaved), 8);
    }

    private static void Persist(BossOptions options)
    {
        if (InGameData.CurrentGame?.dcModel is { } dcm) Persist(options, dcm);
    }

    /// <summary>
    /// Writes the snapshots to the store, so the game can be continued after it was closed
    /// </summary>
    private static void Persist(BossOptions options, DailyChallengeModel dcm)
    {

        // A round whose map save couldn't be written as JSON can still be retried in this session, but isn't in the
        // file; the rounds before and after it are, so one failed round doesn't stop saving for good (#112)
        var written = Saves.Values.Select(entry => entry.Snapshot).Where(snapshot => snapshot.Json != "").ToList();
        if (written.Count == 0) return;

        try
        {
            Store.Save(options, dcm, written);
            lastWritten = (options, dcm);
            failedWrites = 0;
        }
        catch (Exception e)
        {
            failedWrites++;
            ModHelper.Warning<CustomBossChallenge>($"Could not write the custom game to {Store.FilePath}: {e.Message}");
        }
    }

    /// <summary>
    /// At the main menu: the time played since the last round ended belongs to the unfinished game too, also when no round
    /// was finished after continuing it. The rest of the last snapshot stays as it was.
    /// </summary>
    internal static void KeepTimePlayed()
    {
        if (lastWritten is not { } game || !Store.Exists) return;
        var last = Saves.Where(entry => entry.Value.Snapshot.Json != "").OrderBy(entry => entry.Key).LastOrDefault();
        if (last.Value.Snapshot is not { } snapshot) return;

        var saved = snapshot.Stats ?? RunStats.Empty;
        var played = CustomBossRun.Stats.Seconds;
        if (played < saved.Seconds + 1) return;
        Saves[last.Key] = (last.Value.Save, snapshot with {Stats = saved with {Seconds = played}});
        Persist(game.Options, game.Dcm);
    }

    /// <summary>
    /// Takes the snapshots of a continued game back, for its retries
    /// </summary>
    public static void Restore(ContinueGame game)
    {
        Clear();
        lastWritten = (game.Options, game.Dcm);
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
        // The rounds after it are played again; kept, a game closed before the next round ends would go on from the last of them
        foreach (var later in Saves.Keys.Where(r => r > round).ToList()) Saves.Remove(later);
        // The file says so too, or a game closed right after the retry would forget it
        Saves[round] = (entry.Save, entry.Snapshot with {Stats = CustomBossRun.Stats});
        if (CustomBossState.ActiveOptions is { } options) Persist(options);
        InGame.instance.bridge.ContinueFromCheckpoint(entry.Save, new KonFuze(0), isRetryLastRound, false);
    }

    public static void Clear()
    {
        Saves.Clear();
        lastWritten = null;
        failedWrites = 0;
        toldNotSaved = false;
    }

    /// <summary>
    /// The game is over for good (won) or replaced by a new one: nothing is left to continue
    /// </summary>
    public static void Forget()
    {
        Clear();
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
