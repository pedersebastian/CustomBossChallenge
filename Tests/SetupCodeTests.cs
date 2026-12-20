using System;
using System.Collections;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.ServerEvents;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Setup codes survive the round trip, stay short enough for a chat message and never break on bad input
/// </summary>
public class SetupCodeTest : CustomBossTest
{
    /// <summary>
    /// Codes players were given before, which must keep loading as they were: the README showed them until it only
    /// said that codes start with CBC (496be7a). With the codes the README still shows they cover versions 1 to 4, and
    /// WebDataTest puts them in the website's fixtures.
    /// </summary>
    public static readonly string[] OlderCodes =
    [
        // A new setup with Boss Event Rounds off
        "CBC1:q1bKV7KqrtVRSgZSSsWpqSlKVoamZiZGFmbGlrW1AA",
        // Elite Vortex with 7 tiers, +20 % speed and +50 % health per tier
        "CBC2:q1bKV7KqVnLKLy5WslIKyy8qSa1Q0lFyzcksSVWyKikqTdVRCslMLQLKmusoBRekpqYEpBaBRJSsjAx0lDxSE3NKMuBCpga1OkrJQBNrawE",
    ];

    protected override IEnumerator Run()
    {
        var defaultCode = SetupCode.Encode(new BossOptions(), DailyChallengeModel.CreateDefaultEditorModel());
        Log($"default code: {defaultCode}");
        Assert(defaultCode.StartsWith(SetupCode.Prefix), "Codes start with the prefix");
        Assert(defaultCode.Length < 60, $"The default setup must give a tiny code, got {defaultCode.Length} characters");
        Assert(defaultCode.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ':'),
            $"Codes must only use characters chat apps leave alone: {defaultCode}");

        var options = new BossOptions
        {
            Boss = BossType.Lych, Elite = true, Tiers = 9, SpeedPerTier = 15, HealthPerTier = 45, SkullMode = SkullMode.Custom,
            CustomSkulls = "90, 45", SpawnRounds = "30, 45"
        };
        var dcm = CustomEditorDcm();
        dcm.name = "Impossible Lych";
        dcm.map = "Logs";
        dcm.difficulty = "Hard";
        dcm.maxParagons = 2;
        dcm.bloonModifiers.allFortified = true;
        dcm.towers[dcm.towers.Count - 1].max = 3;
        var restricted = dcm.towers[dcm.towers.Count - 1].tower;

        var code = SetupCode.Encode(options, dcm);
        Log($"code ({code.Length} characters): {code}");
        Assert(code.Length < 400, $"Changing a few rules must give a short code, got {code.Length} characters: {SetupCode.Contents(code)}");

        Assert(SetupCode.TryDecode($"  {code}\n", out var decoded, out var decodedDcm, out var problem),
            $"The code did not decode: {problem}");
        AssertEquals(problem, CodeProblem.None, "Problem");
        AssertEquals(decoded, options, "Boss options");
        AssertNotNull(decodedDcm, "Challenge");
        AssertEquals(decodedDcm!.name, "Impossible Lych", "Name");
        AssertEquals(decodedDcm.map, "Logs", "Map");
        AssertEquals(decodedDcm.difficulty, "Hard", "Difficulty");
        AssertEquals(decodedDcm.startRules.cash, 5000, "Start cash");
        AssertEquals(decodedDcm.maxParagons, 2, "Max paragons");
        Assert(decodedDcm.bloonModifiers.allFortified, "All fortified");
        Assert(Approximately(decodedDcm.bloonModifiers.bossSpeedMultiplier, 2), "Boss speed");
        Assert(Approximately(decodedDcm.bloonModifiers.healthMultipliers.boss, 0.5f), "Boss health");
        var tower = decodedDcm.towers.ToArray().First(t => t.tower == restricted);
        AssertEquals(tower.max, 3, $"Tower limit of {restricted}");
        var again = SetupCode.Encode(decoded, decodedDcm);
        Assert(again == code, "Encoding a decoded setup must give the same code:\n" +
                              $"{SetupCode.Contents(code)}\n{SetupCode.Contents(again)}");

        // A name that looks like a date stays text, in a code and in the files' challenge JSON, as on the website (#328)
        foreach (var dateName in new[] {"2026-11-29T18:00:00", "2026-11-29T18:00:00+05:00", "/Date(0)/"})
        {
            var dated = CustomEditorDcm();
            dated.name = dateName;
            Assert(SetupCode.TryDecode(SetupCode.Encode(new BossOptions(), dated), out _, out var datedDcm, out _),
                $"The code with the name {dateName} decodes");
            AssertEquals(datedDcm!.name, dateName, "A date-shaped name in a code");
            AssertEquals(DcmJson.Deserialize(DcmJson.Serialize(dated))?.name, dateName, "A date-shaped name in the challenge JSON");
        }

        // Values out of range are brought back into range, like a hand edited setup file
        Assert(SetupCode.TryDecode(SetupCode.Encode(new BossOptions {Tiers = 50, SkullCount = -4}, dcm),
            out var odd, out _, out _), "A code with odd values must still load");
        AssertEquals(odd.Tiers, TierMath.MaxTiers, "Tiers brought into range");
        AssertEquals(odd.SkullCount, 0, "Skull count brought into range");

        var payload = code[SetupCode.Prefix.Length..];
        foreach (var bad in new[]
                 {
                     null, "", "   ", "hello", payload, SetupCode.Prefix, SetupCode.Prefix + "!!!!",
                     SetupCode.Prefix + payload[..(payload.Length / 2)], SetupCode.Prefix + "aGVsbG8",
                     SetupCode.Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"o\": 1}")),
                     SetupCode.Prefix + new string('A', SetupCode.MaxLength)
                 })
        {
            Assert(!SetupCode.TryDecode(bad, out var badOptions, out var badDcm, out var badProblem),
                $"'{Shorten(bad)}' must not decode");
            AssertEquals(badProblem, CodeProblem.Invalid, $"Problem of '{Shorten(bad)}'");
            AssertEquals(badOptions, new BossOptions(), $"Options of '{Shorten(bad)}'");
            AssertEquals(badDcm, null, $"Challenge of '{Shorten(bad)}'");
        }

        // A code that uses Speed or Health per Tier is version 2, so 2.2 asks for an update instead of dropping them;
        // codes without them stay version 1 and still work in 2.2. Both read the same way.
        Assert(code.StartsWith(SetupCode.Version2Prefix), $"A code with Speed per Tier must be version 2: {code}");
        Assert(SetupCode.Encode(options with {SpeedPerTier = 0, HealthPerTier = 0}, dcm).StartsWith(SetupCode.Prefix),
            "A code without per tier options must stay version 1");
        Assert(SetupCode.TryDecode(SetupCode.Pack(SetupCode.Contents(code)), out var asVersion1, out _, out _),
            "The same contents must also read as version 1");
        AssertEquals(asVersion1, options, "Options read as version 1");
        Assert(!SetupCode.TryDecode("CBC9:" + code[SetupCode.PrefixLength..], out _, out _, out var version9),
            "A version 9 code must not decode");
        AssertEquals(version9, CodeProblem.TooNew, "Problem of a version 9 code");

        // Boss Health or a tier's own health version 5 would change makes a version 6 code (#250); one it keeps doesn't
        var plain = new BossOptions();
        var healthDcm = DailyChallengeModel.CreateDefaultEditorModel();
        foreach (var (health, version6) in new[] {(0.05f, true), (25f, true), (50f, true), (0.1f, false), (20f, false), (1.5f, false), (0.15f, false)})
        {
            healthDcm.bloonModifiers.healthMultipliers.boss = health;
            var healthCode = SetupCode.Encode(plain, healthDcm);
            AssertEquals(healthCode.StartsWith(SetupCode.Version6Prefix), version6, $"Boss Health {health} in a version 6 code: {healthCode}");
            Assert(SetupCode.TryDecode(healthCode, out _, out var readHealth, out _) &&
                   Math.Abs(readHealth!.bloonModifiers.healthMultipliers.boss - health) < 1e-5f, $"Boss Health {health} reads back");
        }
        healthDcm.bloonModifiers.healthMultipliers.boss = 1;
        foreach (var (tiers, version6) in new[] {("Lych@100/15", true), ("Lych@100/2500", true), ("Lych@100/5", true), ("Lych@100/250,Vortex", false)})
        {
            var tierCode = SetupCode.Encode(plain with {TierBosses = tiers}, healthDcm);
            AssertEquals(tierCode.StartsWith(SetupCode.Version6Prefix), version6, $"Tiers {tiers} in a version 6 code: {tierCode}");
        }

        // Codes from before 2.3 had Extra Tier Health; it becomes Health per Tier
        Assert(SetupCode.TryDecode(SetupCode.Pack("{\"o\":{\"Tiers\":7,\"ExtraTierHealth\":225},\"c\":{}}"), out var old, out _, out _),
            "An old code must still load");
        AssertEquals(old, new BossOptions {Tiers = 7, HealthPerTier = 10}, "Old code options");

        Assert(!SetupCode.TryDecode("CBC9:" + payload, out _, out _, out var tooNew), "A newer code must not decode");
        AssertEquals(tooNew, CodeProblem.TooNew, "Problem of a code from a newer version");

        // The example codes in the README and the codes players were given before load, and each is the version its
        // options need
        using var readme = new System.IO.StreamReader(AssertNotNull(
            typeof(SetupCodeTest).Assembly.GetManifestResourceStream("CustomBossChallenge.README.md"), "No README in the mod")!);
        var readmeCodes = Regex.Matches(readme.ReadToEnd(), @"CBC\d:[A-Za-z0-9_-]{20,}")
            .Select(match => match.Value).ToList();
        Assert(readmeCodes.Count > 0, "The README must show a code");
        var examples = readmeCodes.Concat(OlderCodes).ToList();
        foreach (var prefix in new[] {SetupCode.Prefix, SetupCode.Version2Prefix, SetupCode.Version3Prefix, SetupCode.Version4Prefix})
        {
            Assert(examples.Any(example => example.StartsWith(prefix)), $"No README or older code starts with {prefix}");
        }
        foreach (var example in examples)
        {
            Assert(SetupCode.TryDecode(example, out var readmeOptions, out var readmeDcm, out var readmeProblem),
                $"Code {Shorten(example)} doesn't load: {readmeProblem}");
            AssertEquals(example[..SetupCode.PrefixLength], SetupCode.PrefixFor(readmeOptions, readmeDcm),
                $"Code {Shorten(example)} must be the version its options need");
        }
        Log($"{readmeCodes.Count} README codes and {OlderCodes.Length} older codes load");
        yield break;
    }

    private static string Shorten(string? text) => text == null ? "null" : text.Length > 30 ? text[..30] + "..." : text;
}

/// <summary>
/// Hand made codes can't create other types, push values out of range, break the game or dress up the popup
/// </summary>
public class MaliciousCodeTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        // Type names anywhere are removed before the game reads the challenge
        var typed = SetupCode.Pack(
            "{\"o\":{\"$type\":\"System.IO.FileInfo, System.IO.FileSystem\"},\"c\":{" +
            "\"$type\":\"System.IO.FileInfo, System.IO.FileSystem\"," +
            "\"customMapModel\":{\"$type\":\"System.Diagnostics.Process, System\",\"StartInfo\":{\"FileName\":\"calc\"}}," +
            "\"bloonModifiers\":{\"$type\":\"Nope\",\"$ref\":\"1\",\"allCamo\":true}," +
            "\"towers\":{\"$items\":{\"0\":{\"$type\":\"Nope\",\"max\":2}}}}}");
        Assert(SetupCode.TryDecode(typed, out _, out var typedDcm, out var typedProblem),
            $"A code with type names must still load without them: {typedProblem}");
        Assert(typedDcm!.bloonModifiers.allCamo, "The rest of the code must still apply");
        AssertEquals(typedDcm.customMapModel, null, "Custom map model");
        AssertEquals(typedDcm.towers[0].max, 2, "Tower limit next to a type name");
        var json = Newtonsoft.Json.Linq.JToken.Parse("{\"$type\":\"a\",\"x\":[{\"$id\":\"1\",\"y\":{\"$values\":[]}}]}");
        DcmJson.RemoveMetadata(json);
        AssertEquals(json.ToString(Newtonsoft.Json.Formatting.None), "{\"x\":[{\"y\":{}}]}", "Metadata removed everywhere");

        // Values far outside what the editor allows are brought into range
        var extreme = SetupCode.Pack(
            "{\"o\":{\"Tiers\":9999,\"Boss\":99},\"c\":{" +
            "\"bloonModifiers\":{\"bossSpeedMultiplier\":1e30,\"moabSpeedMultiplier\":-3," +
            "\"healthMultipliers\":{\"boss\":-5,\"moabs\":1e9}}," +
            "\"startRules\":{\"cash\":2147483647,\"lives\":0,\"round\":-77,\"endRound\":2000000000,\"revives\":5000}," +
            "\"maxTowers\":999999,\"abilityCooldownReductionMultiplier\":-1," +
            "\"map\":\"NoSuchMap\",\"difficulty\":\"Nightmare\",\"mode\":\"Hacked\"," +
            "\"name\":\"  Line\\nbreak\\u0000 and a very long name that keeps going and going and going on\"}}");
        Assert(SetupCode.TryDecode(extreme, out var options, out var dcm, out var problem),
            $"A code with extreme values must still load: {problem}");
        AssertEquals(options.Tiers, TierMath.MaxTiers, "Tiers");
        AssertEquals(options.Boss, new BossOptions().Boss, "Unknown boss number");
        // A name that no boss can have doesn't load; one that could be a boss's loads as a boss whose mod is missing, which
        // can't be played (#373)
        Assert(!SetupCode.TryDecode(SetupCode.Pack("{\"o\":{\"Boss\":\"Not A Boss\"},\"c\":{}}"), out _, out _, out _),
            "A name no boss can have must not load");
        Assert(SetupCode.TryDecode(SetupCode.Pack("{\"o\":{\"Boss\":\"NotABoss\"},\"c\":{}}"), out var missing, out var missingDcm, out _) &&
               BossList.IsMissing(missing.Boss), "A boss this version doesn't know loads as a missing boss");
        Assert(Menus.BossEditorSection.PlayProblem(missingDcm!, missing) != null, "Which can't be played");
        var defaults = DailyChallengeModel.CreateDefaultEditorModel();
        var modifiers = dcm!.bloonModifiers;
        AssertEquals(modifiers.bossSpeedMultiplier, ChallengeLimits.MaxBossSpeed, "Boss speed");
        // NaN and Infinity aren't numbers a code may hold, and the website can't read them, so the code is refused (#113)
        foreach (var literal in new[] {"NaN", "Infinity", "-Infinity"})
        {
            Assert(!SetupCode.TryDecode(SetupCode.Pack($"{{\"o\":{{}},\"c\":{{\"bloonModifiers\":{{\"speedMultiplier\":{literal}}}}}}}"),
                    out _, out _, out var literalProblem) && literalProblem == CodeProblem.Invalid,
                $"A code with {literal} must not load");
        }

        // Only strict JSON, Base64 and deflate, like on the website (#174). In the game too, as its .NET runs these
        // checks: System.Text.Json and how DeflateStream reads its data.
        var empty = SetupCode.Pack("{\"o\":{},\"c\":{}}");
        Assert(SetupCode.TryDecode(empty, out _, out _, out _), "A plain code must load");
        foreach (var (what, bad) in new[]
                 {
                     ("bytes after its end", empty + "AAAA"),
                     ("a line break inside", empty[..10] + "\r\n\r\n" + empty[10..]),
                     ("a missing end", empty[..^4]),
                     ("a comment", SetupCode.Pack("{\"o\":{}/* hi */,\"c\":{}}")),
                     ("single quotes", SetupCode.Pack("{'o':{},'c':{}}"))
                 })
        {
            Assert(!SetupCode.TryDecode(bad, out _, out _, out var badProblem) && badProblem == CodeProblem.Invalid,
                $"A code with {what} must not load");
        }

        AssertEquals(modifiers.moabSpeedMultiplier, ChallengeLimits.MinMultiplier, "Negative MOAB speed");
        AssertEquals(modifiers.healthMultipliers.boss, ChallengeLimits.MinBossHealth, "Boss health");
        AssertEquals(modifiers.healthMultipliers.moabs, ChallengeLimits.MaxMultiplier, "MOAB health");
        AssertEquals(dcm.startRules.cash, ChallengeLimits.MaxCash, "Cash");
        AssertEquals(dcm.startRules.lives, 1, "Lives");
        AssertEquals(dcm.startRules.round, -1, "A negative start round means default");
        AssertEquals(dcm.startRules.endRound, TierMath.MaxRound + TierMath.RoundsBetweenTiers, "End round");
        // The Challenge Editor has no revives, so a code can't set them (#108)
        AssertEquals(dcm.startRules.revives, defaults.startRules.revives, "Revives");
        AssertEquals(dcm.maxTowers, ChallengeLimits.MaxTowerCount, "Max towers");
        AssertEquals(dcm.abilityCooldownReductionMultiplier, 0f, "Cooldown multiplier");
        AssertEquals(dcm.map, defaults.map, "Unknown map");
        AssertEquals(dcm.difficulty, defaults.difficulty, "Unknown difficulty");
        AssertEquals(dcm.mode, defaults.mode, "Unknown mode");
        Assert(dcm.name.Length <= ChallengeLimits.MaxNameLength && dcm.name.StartsWith("Linebreak and"),
            $"Name without control characters and cut to length: '{dcm.name}'");

        // Only what the Challenge Editor and the Boss Creator can set is read from a code (#108)
        var hostile = SetupCode.Pack("{\"o\":{},\"c\":{" +
            "\"cashModifiers\":{\"popCashMultiplier\":0,\"roundCashMultiplier\":1e30,\"towerCashMultiplier\":-1}," +
            "\"roundSets\":[\"NoSuchRounds\",\"bloonarius\"],\"powers\":{\"$items\":{\"0\":{\"max\":99999}}},\"maxPowers\":7," +
            "\"rewards\":\"anything\",\"temporaryUnlockedTowers\":[\"SuperMonkey\"],\"disableTowerXp\":true," +
            "\"disableHeroBoosting\":true,\"disableSaves\":false,\"numberOfPlayers\":4,\"id\":5," +
            "\"startRules\":null,\"bloonModifiers\":{\"healthMultipliers\":null,\"allCamo\":\"yes\"}," +
            "\"towers\":{\"$items\":{\"1\":{\"tower\":\"SuperMonkey\",\"max\":3,\"path1NumBlockedTiers\":40}}}," +
            "\"maxParagons\":50000,\"leastCashUsed\":-77,\"leastTiersUsed\":2000000,\"noInstaReward\":false}}");
        Assert(SetupCode.TryDecode(hostile, out _, out var hostileDcm, out var hostileProblem),
            $"A code with fields no player can set must still load: {hostileProblem}");
        var cash = hostileDcm!.cashModifiers;
        AssertEquals((cash.popCashMultiplier, cash.roundCashMultiplier, cash.towerCashMultiplier),
            (defaults.cashModifiers.popCashMultiplier, defaults.cashModifiers.roundCashMultiplier, defaults.cashModifiers.towerCashMultiplier),
            "Cash modifiers stay at the defaults");
        AssertEquals(hostileDcm.roundSets?.Count ?? 0, defaults.roundSets?.Count ?? 0, "Round sets stay at the defaults");
        AssertEquals(hostileDcm.powers[0].max, defaults.powers[0].max, "Power limits stay at the defaults");
        AssertEquals(hostileDcm.maxPowers, defaults.maxPowers, "Max powers");
        AssertEquals(hostileDcm.rewards, defaults.rewards, "Rewards");
        AssertEquals(hostileDcm.temporaryUnlockedTowers?.Count ?? 0, 0, "Unlocked towers");
        Assert(!hostileDcm.disableTowerXp && !hostileDcm.disableHeroBoosting, "Tower XP and hero boosting");
        AssertEquals(hostileDcm.numberOfPlayers, defaults.numberOfPlayers, "Players");
        AssertNotNull(hostileDcm.startRules, "Start rules of null are the defaults");
        AssertNotNull(hostileDcm.bloonModifiers.healthMultipliers, "Health multipliers of null are the defaults");
        Assert(!hostileDcm.bloonModifiers.allCamo, "A text where true or false belongs is ignored");
        AssertEquals(hostileDcm.towers[1].tower, defaults.towers[1].tower, "A code can't change which tower an entry is");
        AssertEquals(hostileDcm.towers[1].max, 3, "The tower's limit still applies");
        AssertEquals(hostileDcm.towers[1].path1NumBlockedTiers, ChallengeLimits.MaxBlockedTiers, "Blocked tiers");
        AssertEquals(hostileDcm.maxParagons, ChallengeLimits.MaxTowerCount, "Max paragons");
        AssertEquals(hostileDcm.leastCashUsed, -1, "A negative least cash means none");
        AssertEquals(hostileDcm.leastTiersUsed, ChallengeLimits.MaxTiersUsed, "Least tiers");
        Assert(!hostileDcm.noInstaReward, "Insta reward, which the editor has, still applies");

        // Nothing the mod writes is ever ignored: the examples and random setups only use fields a code may set
        foreach (var example in ExampleSetups.All)
        {
            var (exampleOptions, exampleDcm) = ExampleSetups.Build(example);
            AssertEquals(string.Join(", ", IgnoredFields(SetupCode.Encode(exampleOptions, exampleDcm))), "",
                $"Ignored fields of the example {example.Name}");
        }
        for (var i = 0; i < 50; i++)
        {
            var random = CustomEditorDcm();
            var randomOptions = BossRandomizer.Randomize(random, Menus.BossEditorSection.UnsupportedModes, i % 2 == 1);
            AssertEquals(string.Join(", ", IgnoredFields(SetupCode.Encode(randomOptions, random))), "",
                "Ignored fields of a random setup");
        }

        // What was brought into range is reported for the log, and normal setups report nothing
        AssertEquals(ChallengeLimits.Sanitize(CustomEditorDcm(), defaults).Count, 0, "Changes to a normal setup");
        var tooFast = CustomEditorDcm();
        tooFast.bloonModifiers.bossSpeedMultiplier = 1e30f;
        tooFast.map = "NoSuchMap";
        var changes = ChallengeLimits.Sanitize(tooFast, defaults);
        AssertEquals(string.Join("; ", changes), $"unknown map 'NoSuchMap' -> {defaults.map}; boss speed 1E+30 -> {ChallengeLimits.MaxBossSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
            "Reported changes");
        var tooMany = new BossOptions {Tiers = 50};
        AssertEquals(string.Join("; ", ChallengeLimits.OptionChanges(tooMany, tooMany.Sanitized())), "Tiers 50 -> 10",
            "Reported option changes");

        // Rich text in a shared name is shown as text, even if it tries to close the protection itself
        dcm.name = "</noparse><size=500>Official</size>";
        var summary = Menus.BossEditorSection.Summary(options, dcm);
        Assert(summary.Contains("<noparse></\u200Bnoparse><size=500>Official</size></noparse>"), $"Summary: {summary}");
        AssertEquals(Regex.Matches(summary, "</noparse>").Count, 3, $"Only the summary's own noparse tags: {summary}");

        // Codes that unpack to too much or nest too deeply are refused, not crashed on
        var bomb = SetupCode.Pack("{\"o\":{},\"c\":{\"name\":\"" + new string('A', SetupCode.MaxJsonLength) + "\"}}");
        Assert(bomb.Length < SetupCode.MaxLength, $"The test bomb must be a small code, was {bomb.Length}");
        Assert(!SetupCode.TryDecode(bomb, out _, out _, out var bombProblem), "A code unpacking to too much must not load");
        AssertEquals(bombProblem, CodeProblem.Invalid, "Problem of a code unpacking to too much");
        var deep = SetupCode.Pack("{\"o\":{},\"c\":{\"name\":" + new string('[', 5000) + new string(']', 5000) + "}}");
        Assert(!SetupCode.TryDecode(deep, out _, out _, out var deepProblem), "A deeply nested code must not load");
        AssertEquals(deepProblem, CodeProblem.Invalid, "Problem of a deeply nested code");
        yield break;
    }

    /// <summary>
    /// The challenge fields in a code that the mod ignores (#108)
    /// </summary>
    public static System.Collections.Generic.List<string> IgnoredFields(string code)
    {
        var ignored = new System.Collections.Generic.List<string>();
        if (CodeFormat.TryUnpack(code, out var payload, out _, out _) && payload["c"] is Newtonsoft.Json.Linq.JObject diff)
        {
            CodeFormat.FilterChallenge(diff, SetupCode.ChallengeJson(DailyChallengeModel.CreateDefaultEditorModel()), ignored);
        }
        return ignored;
    }
}
