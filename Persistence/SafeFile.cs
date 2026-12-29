using System.IO;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// Writing the mod's own files
/// </summary>
internal static class SafeFile
{
    /// <summary>
    /// Writes <paramref name="text"/> to a temporary file first and then moves it into place, so a crash can't leave
    /// a half written file behind, and flushes it to disk before the move. When the move fails, the temporary file is
    /// deleted and the error thrown. Creates the folder when it is missing.
    /// </summary>
    public static void WriteAllText(string path, string text) => Write(path, stream =>
    {
        using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), leaveOpen: true);
        writer.Write(text);
    });

    internal static void Write(string path, System.Action<Stream> write)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        // On disk before it takes the file's place, so a crash or power cut right after can't leave an empty file
        var temp = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(true);
            }
            Retry(() =>
            {
                File.Move(temp, path, true);
                return true;
            });
        }
        catch (System.Exception)
        {
            // A file that can't be replaced (read only, in use) keeps its old contents; the temporary file must not
            // stay behind next to it (#230), and one that was only partly written, as on a full disk, takes the space
            // the player has to make
            try
            {
                File.Delete(temp);
            }
            catch (System.Exception)
            {
                // The first error is the one that matters
            }
            throw;
        }
    }

    /// <summary>
    /// Virus scanners and programs that sync folders open a file for a moment right after it was written, so a read or a
    /// move that fails is tried twice more, a moment later
    /// </summary>
    /// <param name="wait">Tests only: instead of waiting</param>
    internal static T Retry<T>(System.Func<T> action, System.Action? wait = null)
    {
        for (var tries = 1;; tries++)
        {
            try
            {
                return action();
            }
            catch (System.Exception e) when (tries < 3 && e is (IOException or System.UnauthorizedAccessException) and not FileNotFoundException)
            {
                if (wait != null) wait();
                else System.Threading.Thread.Sleep(40);
            }
        }
    }
}
