using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Models.ServerEvents;
using MelonLoader.Utils;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// The last setups the player pressed Play on, newest first, kept automatically in a file of their own apart from the
/// saved setups (#261). The file's format is in <see cref="RecentSetupsFormat"/>.
/// <br/>
/// Every setup is kept as a share code, so it gets the same versioning, range checks and protection against damaged
/// data as shared ones.
/// </summary>
public sealed class RecentSetupsStore
{
    public const int Version = RecentSetupsFormat.Version;
    public const int MaxSetups = 10;

    public static readonly RecentSetupsStore Default =
        new(Path.Combine(MelonEnvironment.UserDataDirectory, "CustomBossChallenge", "RecentSetups.json"));

    public string FilePath => file.FilePath;

    /// <summary>The copy of a damaged file, for telling the player</summary>
    public BrokenCopy Copy => file.Copy;

    private readonly RecentSetupsFile file;

    public RecentSetupsStore(string filePath) =>
        file = new RecentSetupsFile(filePath, message => ModHelper.Warning<CustomBossChallenge>(message));

    /// <summary>
    /// The recent setups, newest first; none while the file comes from a newer version of the mod
    /// </summary>
    public List<RecentSetup> All => file.Read().Setups;

    /// <summary>
    /// Whether the file comes from a newer version of the mod, which this version neither shows nor changes
    /// </summary>
    public bool IsTooNew => file.Read().TooNew;

    /// <summary>
    /// Puts the setup at the top, or moves it there when it is already in the list (the same share code), and keeps
    /// the newest <see cref="MaxSetups"/>. Nothing is written while the file comes from a newer version of the mod;
    /// throws an IOException when the file can't be read or written.
    /// </summary>
    public bool Add(BossOptions options, DailyChallengeModel dcm) =>
        Add(SavedSetupsStore.NameOf(options, dcm), SetupCode.Encode(options, dcm), DateTime.UtcNow);

    public bool Add(string name, string code, DateTime played)
    {
        var (setups, tooNew, unreadable) = file.Read();
        if (unreadable) throw new IOException($"{FilePath} can't be read right now, so it isn't written over");
        if (tooNew) return false;

        setups.RemoveAll(setup => setup.Code == code);
        setups.Insert(0, new RecentSetup {Name = name, Code = code, Played = played});
        file.Write(setups.Take(MaxSetups).ToList());
        return true;
    }

    /// <summary>
    /// Takes a setup that can't be read off the list; throws an IOException when the file can't be read or written
    /// </summary>
    public void Remove(RecentSetup recent)
    {
        var (setups, tooNew, unreadable) = file.Read();
        if (unreadable) throw new IOException($"{FilePath} can't be read right now, so it isn't written over");
        if (!tooNew && setups.RemoveAll(setup => setup.Code == recent.Code) > 0) file.Write(setups);
    }

    /// <summary>
    /// Reads a recent setup the way a share code is read: values out of range are brought back, and a setup from a
    /// newer version of the mod gives <see cref="CodeProblem.TooNew"/>
    /// </summary>
    public static bool TryLoad(RecentSetup recent, out BossOptions options, out DailyChallengeModel? dcm,
        out CodeProblem problem) =>
        SetupCode.TryDecode(recent.Code, out options, out dcm, out problem, $"Recent setup '{recent.Name}'");
}
