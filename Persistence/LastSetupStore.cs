using System;
using System.IO;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Models.ServerEvents;
using MelonLoader.Utils;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// Remembers the last Boss Creator setup (boss options + the editor's challenge model) in the mod's own file. The
/// file's format is in <see cref="LastSetupFormat"/>.
/// </summary>
public sealed class LastSetupStore
{
    public const int Version = LastSetupFormat.Version;

    public static readonly LastSetupStore Default =
        new(Path.Combine(MelonEnvironment.UserDataDirectory, "CustomBossChallenge", "LastSetup.json"));

    public string FilePath { get; }

    /// <summary>
    /// A file from a newer version stays in place; say so in the log only once
    /// </summary>
    private bool toldTooNew;

    /// <summary>The copy of a file that couldn't be used, for telling the player</summary>
    public BrokenCopy Copy { get; } = new();

    /// <summary>
    /// The setup couldn't be read when it was loaded, so the Boss Creator started without it. Once the file can be read
    /// again, it is still the player's last setup and not one to write over unseen.
    /// </summary>
    private bool missed;

    public LastSetupStore(string filePath) => FilePath = filePath;

    /// <summary>
    /// Whether the file comes from a newer version of the mod, which this version neither reads nor overwrites
    /// </summary>
    public bool IsTooNew => Check() == FileState.TooNew;

    private enum FileState
    {
        /// <summary>No file, or one this version can write over</summary>
        Writable,

        /// <summary>The file can't be used, so it is copied before it is written over</summary>
        Damaged,

        TooNew,

        /// <summary>The file couldn't be read just now, e.g. because it is locked, so it isn't known which it is</summary>
        Unknown
    }

    private FileState Check()
    {
        if (!File.Exists(FilePath)) return FileState.Writable;
        try
        {
            return LastSetupFormat.Read(File.ReadAllText(FilePath)).Problem switch
            {
                FormatProblem.TooNew => FileState.TooNew,
                FormatProblem.Invalid => FileState.Damaged,
                _ => FileState.Writable
            };
        }
        catch (Exception)
        {
            return FileState.Unknown;
        }
    }

    /// <summary>
    /// Saves the setup, unless the file comes from a newer version of the mod or couldn't be read to find out (#110)
    /// </summary>
    public void Save(BossOptions options, DailyChallengeModel dcm)
    {
        switch (Check())
        {
            case FileState.TooNew:
                TellTooNew();
                return;
            case FileState.Unknown:
                ModHelper.Warning<CustomBossChallenge>($"Not saving the Boss Creator setup: {FilePath} can't be read right now");
                return;
            case FileState.Damaged:
            case FileState.Writable when missed && File.Exists(FilePath):
                Copy.Make(FilePath);
                break;
        }
        SafeFile.WriteAllText(FilePath, LastSetupFormat.Write(options, DcmJson.Serialize(dcm)));
        missed = false;
    }

    private void TellTooNew()
    {
        if (!toldTooNew) ModHelper.Warning<CustomBossChallenge>($"Keeping {FilePath} from a newer version of the mod");
        toldTooNew = true;
    }

    /// <summary>
    /// Loads the saved setup. Returns false (and logs a warning for a broken file or one from a newer version of the
    /// mod) when there is nothing usable.
    /// </summary>
    public bool TryLoad(out BossOptions options, out DailyChallengeModel? dcm)
    {
        options = new BossOptions();
        dcm = null;
        missed = false;
        if (!File.Exists(FilePath)) return false;

        string text;
        try
        {
            text = SafeFile.Retry(() => File.ReadAllText(FilePath));
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Can't read the Boss Creator setup {FilePath} right now: {e.Message}");
            missed = true;
            return false;
        }

        try
        {
            var read = LastSetupFormat.Read(text);
            if (read.Problem == FormatProblem.TooNew)
            {
                TellTooNew();
                return false;
            }
            var file = read.Value ?? throw new InvalidDataException(read.Error);

            dcm = DcmJson.Deserialize(file.Challenge) ?? throw new InvalidDataException("No challenge");

            options = file.Options;
            var changes = read.Changes.ToList();
            changes.AddRange(ChallengeLimits.Sanitize(dcm, BossMode.DefaultDcm(options)));
            ChallengeLimits.Report($"Boss Creator setup {FilePath}", changes);
            return true;
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Ignoring unreadable Boss Creator setup {FilePath}: {e.Message}");
            // The Boss Creator starts from the defaults now and writes them when it closes
            Copy.Make(FilePath);
            options = new BossOptions();
            dcm = null;
            return false;
        }
    }
}
