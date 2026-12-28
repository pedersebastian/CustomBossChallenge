using System;
using System.IO;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// The copy of a file with setups in it that can't be used, made before the mod writes over the file, so nothing of the
/// player's is lost for good (#182, #230)
/// </summary>
public sealed class BrokenCopy
{
    private string? kept;

    /// <summary>
    /// Where the file is copied to: next to it, named by its last write time, so a later, different breakage doesn't
    /// replace the copy
    /// </summary>
    public static string PathFor(string path) => $"{path}.{File.GetLastWriteTimeUtc(path):yyyyMMdd-HHmmss}.broken";

    /// <summary>Copies the file; one that can't be copied either is left</summary>
    public void Make(string path)
    {
        try
        {
            var copy = PathFor(path);
            var isNew = !File.Exists(copy);
            File.Copy(path, copy, true);
            // The same file is found again each time the game starts, until something is saved; the player is told once
            if (isNew) kept = Path.GetFileName(copy);
        }
        catch (Exception)
        {
            // Nothing more can be done about a file that can't be copied either
        }
    }

    /// <summary>The name of a copy made since the last call, for telling the player; null when there is none</summary>
    public string? Take()
    {
        var name = kept;
        kept = null;
        return name;
    }
}
