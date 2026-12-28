using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Api;

/// <summary>Finds a file among those built into a DLL. Kept free of the game's types for the unit tests</summary>
internal static class EmbeddedFile
{
    /// <summary>
    /// The resource that is <paramref name="file"/>: the compiler names them after the project and their folder with dots
    /// between ("MyBossMod.Rounds.rounds.json"), so the end of the name counts. Null when there is none, or more than one.
    /// </summary>
    internal static string? Find(IEnumerable<string> resources, string file)
    {
        if (string.IsNullOrWhiteSpace(file)) return null;
        var end = file.Replace('\\', '.').Replace('/', '.').TrimStart('.');
        var all = resources.ToArray();
        if (all.FirstOrDefault(name => name == end) is { } same) return same;
        var found = all.Where(name => name.EndsWith("." + end, StringComparison.OrdinalIgnoreCase)).ToArray();
        return found.Length == 1 ? found[0] : null;
    }
}
