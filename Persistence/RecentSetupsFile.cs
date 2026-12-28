using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// Reading and writing RecentSetups.json, without the game. A file that is damaged, as a whole or in some of its
/// setups, is copied before anything is written over it, so saving a setup never throws away the player's old ones
/// for good (#182, #230).
/// </summary>
public sealed class RecentSetupsFile
{
    private static readonly UTF8Encoding Strict = new(false, true);

    public string FilePath { get; }

    private readonly Action<string> warn;

    /// <summary>
    /// A file from a newer version stays in place; say so in the log only once
    /// </summary>
    private bool toldTooNew;

    /// <summary>
    /// A damaged file is read again each time the list is shown or a name checked; it's logged and copied once for
    /// each version of it (#182)
    /// </summary>
    private readonly FileChange broken = new();

    public RecentSetupsFile(string filePath, Action<string> warn)
    {
        FilePath = filePath;
        this.warn = warn;
    }

    /// <summary>
    /// A file that couldn't be read just now is logged once until it can be read again
    /// </summary>
    private bool toldUnreadable;

    /// <summary>
    /// The setups that could be read; none while the file comes from a newer version of the mod, or while it can't be
    /// read at all just now (<paramref name="Unreadable"/>), e.g. because another program has it locked. Neither may be
    /// written over: the setups in it would be lost (#327).
    /// </summary>
    public (List<RecentSetup> Setups, bool TooNew, bool Unreadable) Read()
    {
        if (!File.Exists(FilePath)) return ([], false, false);

        byte[] bytes;
        try
        {
            // Tried again only the first time: a file that stays locked would make every read of the list wait
            bytes = toldUnreadable ? File.ReadAllBytes(FilePath) : SafeFile.Retry(() => File.ReadAllBytes(FilePath));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!toldUnreadable) warn($"Can't read the recent setups {FilePath} right now: {e.Message}");
            toldUnreadable = true;
            return ([], false, true);
        }
        toldUnreadable = false;

        FormatRead<List<RecentSetup>> read;
        var badText = false;
        try
        {
            var start = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
            string text;
            try
            {
                text = Strict.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                // Bytes that aren't text become "?"-like characters, which may change or drop a setup
                badText = true;
                text = Encoding.UTF8.GetString(bytes, start, bytes.Length - start);
            }
            read = RecentSetupsFormat.Read(text);
        }
        catch (Exception e)
        {
            read = FormatRead<List<RecentSetup>>.Invalid(e.Message);
        }

        switch (read.Problem)
        {
            case FormatProblem.TooNew:
                if (!toldTooNew) warn($"Keeping {FilePath} from a newer version of the mod");
                toldTooNew = true;
                return ([], true, false);
            case FormatProblem.Invalid:
                KeepBroken($"Ignoring unreadable recent setups {FilePath}: {read.Error}");
                return ([], false, false);
        }

        if (badText || read.Changes.Count > 0)
        {
            KeepBroken($"Ignoring {read.Changes.Count} damaged recent setup(s) in {FilePath}" +
                       (badText ? ", which has text that isn't UTF-8" : ""));
        }
        return (read.Value!, false, false);
    }

    public void Write(List<RecentSetup> setups) => SafeFile.WriteAllText(FilePath, RecentSetupsFormat.Write(setups));

    /// <summary>
    /// Keeps the damaged file, since the next save writes only what could be read. The copy is named by the damaged
    /// file's time, so a later, different breakage doesn't replace it.
    /// </summary>
    private void KeepBroken(string message)
    {
        if (!broken.IsNew(FilePath)) return;
        warn(message);
        Copy.Make(FilePath);
    }

    /// <summary>The copy of a damaged file, for telling the player</summary>
    public BrokenCopy Copy { get; } = new();

    /// <summary>
    /// Where a damaged file is copied to: next to it, named by its last write time
    /// </summary>
    public string BrokenPath => BrokenCopy.PathFor(FilePath);
}
