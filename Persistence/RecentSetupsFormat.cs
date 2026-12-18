using System;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// A setup the player pressed Play on: its name, its share code and when it was played
/// </summary>
public sealed class RecentSetup
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public DateTime Played { get; set; }
}

/// <summary>
/// The format of RecentSetups.json, without the game. See <see cref="RecentSetupsStore"/>.
/// </summary>
public static class RecentSetupsFormat
{
    /// <summary>
    /// The file version. Every setup is a share code, which has a version of its own, so new options don't need a new
    /// file version. A file with a higher version is left alone.
    /// </summary>
    public const int Version = 1;

    private sealed class FileJson
    {
        public int Version { get; set; }
        public List<RecentSetup?>? Setups { get; set; }
    }

    private static readonly JsonSerializer Serializer = JsonSerializer.Create(FormatJson.Plain);

    public static string Write(IEnumerable<RecentSetup> setups) =>
        JsonConvert.SerializeObject(new FileJson {Version = Version, Setups = setups.ToList<RecentSetup?>()},
            FormatJson.Plain);

    /// <summary>
    /// The setups in the file, newest first as written. Setups without a code, and later ones with a code already
    /// listed, are left out; <see cref="FormatRead{T}.Changes"/> says so once for each.
    /// </summary>
    public static FormatRead<List<RecentSetup>> Read(string text)
    {
        // Each setup is read on its own, so one damaged setup doesn't hide the others
        JObject? file;
        try
        {
            file = JsonConvert.DeserializeObject<JToken>(text, FormatJson.Plain) switch
            {
                null => null,
                JObject obj => obj,
                _ => throw new JsonSerializationException("Not an object")
            };
        }
        catch (Exception e)
        {
            return FormatRead<List<RecentSetup>>.Invalid(e.Message);
        }

        var version = file?["Version"] is JValue {Type: JTokenType.Integer, Value: var number}
            ? number switch {long l => l, int i => i, System.Numerics.BigInteger big => big > 0 ? long.MaxValue : 0, _ => 0}
            : 0;
        if (version > Version) return FormatRead<List<RecentSetup>>.TooNew((int) Math.Min(version, int.MaxValue));

        var entries = file?["Setups"];
        if (entries is not (null or JArray or {Type: JTokenType.Null}))
        {
            return FormatRead<List<RecentSetup>>.Invalid("The setups aren't a list");
        }

        var setups = new List<RecentSetup>();
        var changes = new List<string>();
        foreach (var entry in entries as JArray ?? [])
        {
            RecentSetup? setup;
            try
            {
                setup = entry.ToObject<RecentSetup?>(Serializer);
            }
            catch (Exception)
            {
                changes.Add("a damaged recent setup was left out");
                continue;
            }

            if (setup == null || string.IsNullOrWhiteSpace(setup.Code) || setups.Any(other => other.Code == setup.Code))
            {
                changes.Add("a damaged recent setup was left out");
                continue;
            }

            // The name is only for the list; a code that has none is still worth keeping
            setup.Name = ChallengeLimits.CleanName(setup.Name, "");
            setups.Add(setup);
        }

        return FormatRead<List<RecentSetup>>.Read(setups, changes);
    }
}
