using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace CustomBossChallenge.Persistence;

/// <summary>
/// Why a file of the mod couldn't be read
/// </summary>
public enum FormatProblem
{
    None,

    /// <summary>The file comes from a newer version of the mod. It must be left alone: not used, overwritten or moved.</summary>
    TooNew,

    /// <summary>The file can't be read</summary>
    Invalid
}

/// <summary>
/// What reading one of the mod's files gave: the file, or why there is none
/// </summary>
/// <param name="Changes">What was brought into range while reading, for the log</param>
public sealed record FormatRead<T>(FormatProblem Problem, T? Value, string Error, IReadOnlyList<string> Changes)
    where T : class
{
    public static FormatRead<T> Read(T value, IReadOnlyList<string> changes) => new(FormatProblem.None, value, "", changes);
    public static FormatRead<T> TooNew(int version) => new(FormatProblem.TooNew, null, $"Version {version} is from a newer version of the mod", []);
    public static FormatRead<T> Invalid(string error) => new(FormatProblem.Invalid, null, error, []);
}

/// <summary>
/// The JSON settings of the mod's files. The formats (ContinueFormat, LastSetupFormat, SavedSetupsFormat) turn
/// their files into JSON text and back without the game, so the unit tests can check files from every released version
/// (UnitTests/Fixtures/saves/). The stores around them find the files and handle the game's types.
/// </summary>
internal static class FormatJson
{
    /// <summary>Boss options are written with their enums as names</summary>
    public static readonly JsonSerializerSettings WithEnumNames = new()
    {
        Formatting = Formatting.Indented,
        DateParseHandling = DateParseHandling.None,
        Converters = {new StringEnumConverter()}
    };

    public static readonly JsonSerializerSettings Plain = new()
    {
        Formatting = Formatting.Indented, DateParseHandling = DateParseHandling.None
    };

    /// <summary>
    /// Like <see cref="JToken.Parse(string)"/>, but text that looks like a date stays text. Newtonsoft turns a string such
    /// as "2026-11-29T18:00:00" into a date by default, which drops or changes a challenge name the website keeps (#328).
    /// </summary>
    public static JToken Parse(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json)) {DateParseHandling = DateParseHandling.None};
        var token = JToken.ReadFrom(reader);
        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment) throw new JsonReaderException("Additional text found in the JSON");
        }
        return token;
    }

    /// <summary>Like <see cref="JObject.Parse(string)"/>, with text that looks like a date kept as text</summary>
    public static JObject ParseObject(string json) =>
        Parse(json) as JObject ?? throw new JsonReaderException("The JSON isn't an object");
}
