using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomBossChallenge.Persistence;
using CustomBossChallenge.Config;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Paste finds the code in a link to the website, with the same cases as the website (web/test/link-cases.json)
/// </summary>
public class CodeFormatTests
{
    public static IEnumerable<object[]> Cases()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "web", "test", "link-cases.json"))) folder = folder.Parent;
        if (folder == null) throw new FileNotFoundException("web/test/link-cases.json not found above " + AppContext.BaseDirectory);

        var file = JObject.Parse(File.ReadAllText(Path.Combine(folder.FullName, "web", "test", "link-cases.json")));
        foreach (var entry in (JArray) file["cases"]!) yield return [(string) entry["text"]!, (string) entry["code"]!];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ExtractCode_finds_the_code_like_the_website(string text, string code) =>
        Assert.Equal(code, CodeFormat.ExtractCode(text));

    /// <summary>
    /// A code's options with values of every JSON type, from web/test/option-cases.json, which the website reads too
    /// </summary>
    public static IEnumerable<object[]> OptionCases()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "web", "test", "option-cases.json"))) folder = folder.Parent;
        if (folder == null) throw new FileNotFoundException("web/test/option-cases.json not found above " + AppContext.BaseDirectory);

        var file = JObject.Parse(File.ReadAllText(Path.Combine(folder.FullName, "web", "test", "option-cases.json")));
        foreach (var entry in (JArray) file["cases"]!)
        {
            yield return [entry["o"]!.ToString(Formatting.None), entry["options"]!.ToString(Formatting.None)];
        }
    }

    private static readonly JsonSerializer OptionsSerializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        Converters = {new BossNameConverter()}
    });

    /// <summary>The options as SetupCode.TryDecode reads them</summary>
    /// <param name="keepRandomTiers">Whether the code's version holds RandomTiers (#270)</param>
    private static JObject Read(JObject diff, bool keepRandomTiers = false) =>
        JObject.FromObject(ReadOptions(diff, keepRandomTiers), OptionsSerializer);

    private static BossOptions ReadOptions(JObject diff, bool keepRandomTiers = false)
    {
        var json = JObject.FromObject(new BossOptions(), OptionsSerializer);
        CodeFormat.Apply(json, CodeFormat.TypedOptions(diff));
        return json.ToObject<BossOptions>(OptionsSerializer)!.SanitizedFromCode(keepRandomTiers);
    }

    /// <summary>
    /// Codes that only one of the mod and the website used to read (#174), from web/test/code-strictness.json, which
    /// web/test/code-strictness.test.ts reads too
    /// </summary>
    public static IEnumerable<object[]> StrictnessCases()
    {
        var file = JObject.Parse(WebFile("test", "code-strictness.json"));
        foreach (var entry in (JArray) file["cases"]!) yield return [(string) entry["name"]!, entry.ToString(Formatting.None)];
    }

    [Fact]
    public void A_code_with_huge_Spawn_Rounds_keeps_at_most_ten_rounds()
    {
        // Close to the most a code may unpack to (#182)
        var rounds = string.Join(", ", Enumerable.Range(1, 120_000).Select(i => 40 + i % 900));
        var json = new JObject {["o"] = new JObject {["Tiers"] = 10, ["SpawnRounds"] = rounds}, ["c"] = new JObject()}.ToString(Formatting.None);
        Assert.True(json.Length is > 500_000 and < CodeFormat.MaxJsonLength, $"The test code unpacks to {json.Length} characters");

        Assert.True(CodeFormat.TryUnpack(CodeFormat.Pack(json, CodeFormat.Version2Prefix), out var payload, out var problem, out var error),
            $"{problem} {error}");
        var options = ReadOptions((JObject) payload["o"]!);
        Assert.Equal("41, 42, 43, 44, 45, 46, 47, 48, 49, 50", options.SpawnRounds);
        Assert.Equal(TierMath.SpawnRounds(10, rounds), options.EffectiveSpawnRounds);
    }

    [Theory]
    [MemberData(nameof(StrictnessCases))]
    public void Codes_are_read_as_strictly_as_on_the_website(string name, string vector)
    {
        var entry = JObject.Parse(vector);
        var code = CodeFormat.Pack((string) entry["json"]!, CodeFormat.Version5Prefix);
        if (entry["codeCut"] is { } cut) code = code[..^(int) cut];
        if (entry["codeInsert"] is { } insert) code = code.Insert(CodeFormat.PrefixLength + 8, (string) insert!);
        code = (string?) entry["codePrefix"] + code + (string?) entry["codeSuffix"];

        BossOptions? options = null;
        string? why = null;
        if (CodeFormat.TryUnpack(code, out var payload, out var problem, out var error))
        {
            try
            {
                options = ReadOptions((JObject?) payload["o"] ?? new JObject());
            }
            catch (Exception e)
            {
                why = e.Message;
            }
        }
        else why = $"{problem} {error}";

        Assert.True((bool) entry["ok"]! == (options != null), $"{name}: expected ok = {entry["ok"]}, got {why ?? "ok"}");
        if (options == null) return;

        if (entry["tiers"] is { } tiers) Assert.Equal((int) tiers, options.Tiers);
        if (entry["spawnRounds"] is JArray rounds) Assert.Equal(rounds.Select(round => (int) round), options.EffectiveSpawnRounds);
        if (entry["customSkulls"] is JArray skulls)
        {
            Assert.Equal(skulls.Select(skull => Math.Round((double) skull, 4)),
                SkullMath.ParseCustom(options.CustomSkulls)!.Select(skull => Math.Round((double) skull, 4)));
        }

        if (entry["tierBosses"] is JArray bosses)
        {
            Assert.Equal(bosses.Select(boss => ((string?) boss[0], (bool) boss[1]!)),
                TierBossMath.Parse(options.TierBosses).Select(tier => (tier.Boss, tier.Elite)));
        }
    }

    [Theory]
    [MemberData(nameof(OptionCases))]
    public void Options_of_every_JSON_type_are_read_like_on_the_website(string o, string expected)
    {
        // A name nobody has registered is a boss whose mod isn't installed and is kept (#373); the website drops it until
        // it learns the same (#374), so these cases are checked by MissingBossTests instead
        if (JObject.Parse(o) is {Count: 1} single && single.Properties().First() is {Name: "Boss" or "TierBosses"} property &&
            property.Value.Type == JTokenType.String &&
            (string?) property.Value is "True" or "true" or "EvenlySpaced" or "evenlyspaced" or "Custom")
        {
            return;
        }

        string actual;
        try
        {
            var read = Read(JObject.Parse(o));
            var defaults = Read(new JObject());
            var changed = new JObject();
            foreach (var (key, value) in read)
            {
                if (!JToken.DeepEquals(value, defaults[key])) changed[key] = value;
            }
            foreach (var (key, _) in defaults)
            {
                if (read[key] == null) changed[key] = JValue.CreateNull();
            }
            actual = changed.ToString(Formatting.None);
        }
        catch (Exception e) when (e is FormatException or JsonException or ArgumentException or OverflowException)
        {
            actual = "\"error\"";
        }

        Assert.True(JToken.DeepEquals(JToken.Parse(expected), JToken.Parse(actual)), $"{o}: expected {expected}, got {actual}");
    }

    private static string WebFile(params string[] path)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine([folder.FullName, "web", ..path]))) folder = folder.Parent;
        if (folder == null) throw new FileNotFoundException($"web/{string.Join("/", path)} not found above " + AppContext.BaseDirectory);
        return File.ReadAllText(Path.Combine([folder.FullName, "web", ..path]));
    }

    /// <summary>
    /// Codes the website's Studio made (#12), from web/test/website-codes.json, which web/test/website-codes.test.ts
    /// writes with the website's own encoder
    /// </summary>
    public static IEnumerable<object[]> WebsiteCodes()
    {
        var file = JObject.Parse(WebFile("test", "website-codes.json"));
        foreach (var entry in (JArray) file["codes"]!)
        {
            yield return
            [
                (string) entry["name"]!, (string) entry["code"]!, entry["options"]!.ToString(Formatting.None),
                entry["challenge"]!.ToString(Formatting.None)
            ];
        }
    }

    [Theory]
    [MemberData(nameof(WebsiteCodes))]
    public void Codes_made_on_the_website_load_in_the_mod_unchanged(string name, string code, string options, string challenge)
    {
        Assert.True(CodeFormat.TryUnpack(code, out var payload, out var problem, out var error), $"{name}: {problem} {error}");

        // The options the website meant, after the mod's own typing and Sanitized
        var read = Read((JObject?) payload["o"] ?? new JObject(), CodeFormat.HoldsRandomTiers(code));
        Assert.True(JToken.DeepEquals(JObject.Parse(options), read), $"{name}: expected {options}, got {read.ToString(Formatting.None)}");

        // Every challenge change is one a code may make, so the mod drops none of them
        var defaults = (JObject) JObject.Parse(WebFile("src", "data", "game.json"))["defaultChallenge"]!;
        var dropped = new List<string>();
        var kept = CodeFormat.FilterChallenge((JObject?) payload["c"] ?? new JObject(), defaults, dropped);
        Assert.Empty(dropped);
        Assert.True(JToken.DeepEquals(JObject.Parse(challenge), kept), $"{name}: expected {challenge}, got {kept.ToString(Formatting.None)}");
    }

    [Theory]
    [InlineData("2026-11-29T18:00:00")]
    [InlineData("2026-11-29T18:00:00+05:00")]
    [InlineData("/Date(0)/")]
    public void A_name_that_looks_like_a_date_stays_the_name(string name)
    {
        // Newtonsoft reads such text as a date by default, and a date isn't a name, so it was dropped (#328)
        var json = new JObject {["o"] = new JObject(), ["c"] = new JObject {["name"] = name}}.ToString(Formatting.None);
        Assert.True(CodeFormat.TryUnpack(CodeFormat.Pack(json, CodeFormat.Version2Prefix), out var payload, out _, out _));

        var defaults = (JObject) JObject.Parse(WebFile("src", "data", "game.json"))["defaultChallenge"]!;
        var dropped = new List<string>();
        var kept = CodeFormat.FilterChallenge((JObject) payload["c"]!, defaults, dropped);
        Assert.Empty(dropped);
        Assert.Equal(JTokenType.String, kept["name"]!.Type);
        Assert.Equal(name, (string?) kept["name"]);
    }

    [Theory]
    [InlineData("{\"o\":{},\"c\":{\"bloonModifiers\":{\"speedMultiplier\":NaN}}}")]
    [InlineData("{\"o\":{},\"c\":{\"cash\":Infinity}}")]
    [InlineData("{\"o\":{},\"c\":{\"cash\":-Infinity}}")]
    [InlineData("{\"o\":{\"Tiers\":NaN},\"c\":{}}")]
    public void A_code_with_NaN_or_Infinity_is_refused_like_on_the_website(string json)
    {
        Assert.False(CodeFormat.TryUnpack(CodeFormat.Pack(json, CodeFormat.Version2Prefix), out _, out var problem, out _));
        Assert.Equal(CodeProblem.Invalid, problem);
    }

    [Theory]
    [InlineData("{\"o\":{},\"c\":{\"name\":\"NaN Infinity\"}}")]
    [InlineData("{\"o\":{},\"c\":{\"name\":\"a \\\" NaN\"}}")]
    [InlineData("{\"o\":{},\"c\":{\"cash\":1e400}}")]
    public void NaN_in_text_and_numbers_too_large_still_unpack(string json) =>
        Assert.True(CodeFormat.TryUnpack(CodeFormat.Pack(json, CodeFormat.Version2Prefix), out _, out _, out _));

    [Fact]
    public void A_link_reads_back_as_the_code()
    {
        var code = CodeFormat.Pack("{\"o\":{},\"c\":{}}", CodeFormat.Version2Prefix);
        var link = CodeFormat.Link(code);

        Assert.Equal(CodeFormat.WebsiteUrl + "#code=" + code, link);
        Assert.True(CodeFormat.TryUnpack(link, out _, out var problem, out _));
        Assert.Equal(CodeProblem.None, problem);
    }

    [Theory]
    [InlineData(CodeFormat.Prefix)]
    [InlineData(CodeFormat.Version2Prefix)]
    [InlineData(CodeFormat.Version3Prefix)]
    [InlineData(CodeFormat.Version4Prefix)]
    [InlineData(CodeFormat.Version5Prefix)]
    [InlineData(CodeFormat.Version6Prefix)]
    [InlineData(CodeFormat.Version7Prefix)]
    [InlineData(CodeFormat.Version8Prefix)]
    public void Every_known_version_is_read(string prefix)
    {
        Assert.True(CodeFormat.TryUnpack(CodeFormat.Pack("{\"o\":{},\"c\":{}}", prefix), out _, out var problem, out _));
        Assert.Equal(CodeProblem.None, problem);
    }

    [Fact]
    public void A_link_to_a_newer_code_still_says_it_is_too_new()
    {
        Assert.False(CodeFormat.TryUnpack(CodeFormat.WebsiteUrl + "#code=CBC9:abc", out _, out var problem, out _));
        Assert.Equal(CodeProblem.TooNew, problem);
    }

    [Theory]
    [InlineData(1.0, "", false)]
    [InlineData(0.1, "", false)]
    [InlineData(20.0, "", false)]
    [InlineData(0.15, "", false)]
    [InlineData(0.05, "", true)]
    [InlineData(20.1, "", true)]
    [InlineData(50.0, "", true)]
    [InlineData(1.0, "10,250,2000", false)]
    [InlineData(1.0, "5", true)]
    [InlineData(1.0, "15", true)]
    [InlineData(1.0, "2010", true)]
    public void Health_version_5_would_change_needs_version_6(double bossHealth, string tierHealths, bool needed) =>
        Assert.Equal(needed, CodeFormat.NeedsVersion6(bossHealth,
            tierHealths.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)));

    [Theory]
    [InlineData("CBC7:abc", 7)]
    [InlineData("CBC12:abc", 12)]
    [InlineData("  CBC1:abc ", 1)]
    [InlineData(CodeFormat.WebsiteUrl + "#code=CBC7:abc", 7)]
    [InlineData("CBCx:abc", 0)]
    [InlineData("CBC:abc", 0)]
    [InlineData("hello", 0)]
    [InlineData(null, 0)]
    public void The_version_of_a_code(string? code, int version) => Assert.Equal(version, CodeFormat.VersionOf(code));

    [Fact]
    public void Only_version_7_keeps_which_tiers_were_Random()
    {
        // Version 6 readers drop RandomTiers (#236), so a hand made older code with it still reads without it (#270)
        var diff = JObject.Parse("{\"Tiers\":3,\"TierBosses\":\"Lych,Vortex,Phayze\",\"RandomTiers\":\"3, 2,2,9\"}");
        Assert.Null(ReadOptions(diff).RandomTiers);
        Assert.Equal("2,3", ReadOptions(diff, CodeFormat.HoldsRandomTiers("CBC7:x")).RandomTiers);
        Assert.False(CodeFormat.HoldsRandomTiers("CBC6:x"));
        Assert.True(CodeFormat.HoldsRandomTiers("CBC8:x"));
    }
}
