using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity;
using Il2CppNinjaKiwi.Localization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The website (web/) reads share codes without the game, so it needs what only the game knows: the default
/// challenge codes are made against, the bosses' health, speed and skulls, and the names of maps and towers. It also
/// gets the look of tiers above 5 (<see cref="TierLook"/>), so the website's effect matches the game's, and example codes and fixtures: codes with what the mod reads from them, which the website's tests must match.
/// <br/>
/// Started with the environment variable <c>CBC_WEB_DATA=&lt;repo&gt;/web/src/data</c>, this writes those files.
/// Otherwise it checks that the files in the repo still match the game and the mod, so a game update or a change to
/// the mod's code math is noticed.
/// <br/>
/// The names of maps, towers, modes and difficulties are the game's own texts in the game's language, and the website
/// is English: in another language the names aren't compared, and the files can't be written (#218).
/// </summary>
public class WebDataTest : CustomBossTest
{
    public const string EnvironmentVariable = "CBC_WEB_DATA";

    public static readonly string[] Files = {"game.json", "tierlook.json", "examples.json", "fixtures.json"};

    /// <summary>The parts of game.json that hold the game's texts, in the game's language</summary>
    public static readonly string[] Names = {"maps", "towers", "modes", "difficulties"};

    private static bool English => LocalizationManager.Instance.ActiveLanguage.ToString() == "English";

    /// <summary>game.json with the game's texts left out, keeping which maps, towers, modes and difficulties there are</summary>
    private static JToken WithoutNames(JToken gameJson)
    {
        var copy = gameJson.DeepClone();
        foreach (var part in Names)
        {
            if (copy[part] is not JObject names) continue;
            foreach (var name in names.Properties()) name.Value = "";
        }
        return copy;
    }

    protected override IEnumerator Run()
    {
        var data = new Dictionary<string, JToken>
        {
            ["game.json"] = GameInfo(),
            ["tierlook.json"] = TierLookInfo(),
            ["examples.json"] = Examples(),
            ["fixtures.json"] = Fixtures()
        };

        foreach (var (file, json) in data)
        {
            Assert(PlayerDefaultName.Length == 0 || !json.ToString().Contains(PlayerDefaultName), $"{file} contains the player's name");
        }

        var folder = System.Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrEmpty(folder))
        {
            if (!English)
            {
                Fail($"{EnvironmentVariable} writes the website's English names of maps and towers: switch the game to " +
                     $"English first (it is in {LocalizationManager.Instance.ActiveLanguage})");
                yield break;
            }
            Directory.CreateDirectory(folder);
            foreach (var (file, json) in data)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!);
                File.WriteAllText(Path.Combine(folder, file), json.ToString(Formatting.Indented).Replace("\r\n", "\n") + "\n");
                Log($"wrote {Path.Combine(folder, file)}");
            }

            // The mod still has the old files built in; the next run after rebuilding checks the new ones
            Skip($"wrote the files instead of checking them ({EnvironmentVariable})");
            yield break;
        }

        // Only Debug builds carry the files (see CustomBossChallenge.csproj), so a Release build has nothing to check
        if (typeof(WebDataTest).Assembly.GetManifestResourceStream("CustomBossChallenge.web." + Files[0]) == null)
        {
            Skip("web data is only built into Debug builds: build Debug to check it");
            yield break;
        }

        if (!English) Log($"the game is in {LocalizationManager.Instance.ActiveLanguage}: the names in game.json are only checked in English");
        foreach (var (file, json) in data)
        {
            var stream = typeof(WebDataTest).Assembly.GetManifestResourceStream("CustomBossChallenge.web." + file.Replace('/', '.'));
            var committed = stream == null ? null : JToken.Parse(new StreamReader(stream).ReadToEnd());
            // Through text like the file, so the game's floats (0.8333f) compare equal to the numbers read back (0.8333)
            var current = JToken.Parse(json.ToString(Formatting.None));
            if (!English && file == "game.json" && committed != null)
            {
                committed = WithoutNames(committed);
                current = WithoutNames(current);
            }
            Assert(committed != null && JToken.DeepEquals(committed, current),
                $"web/src/data/{file} is out of date ({FirstDifference(committed, current)}): run the tests with " +
                $"{EnvironmentVariable}=<repo>/web/src/data and rebuild (see CONTRIBUTING.md)");
        }

        yield break;
    }

    /// <summary>Where two JSON values first differ, with both sides, so a failure says what changed</summary>
    private static string FirstDifference(JToken? committed, JToken current)
    {
        if (committed == null) return "not in the mod";
        if (committed.Type != current.Type) return $"{current.Path}: {committed} in the file, {current} now";
        switch (committed)
        {
            case JObject before:
                var after = (JObject) current;
                foreach (var property in before.Properties().Select(p => p.Name).Union(after.Properties().Select(p => p.Name)))
                {
                    if (!after.ContainsKey(property)) return $"{before[property]!.Path}: gone now";
                    if (!before.ContainsKey(property)) return $"{after[property]!.Path}: new now";
                    if (!JToken.DeepEquals(before[property], after[property])) return FirstDifference(before[property], after[property]!);
                }
                break;
            case JArray beforeItems:
                var afterItems = (JArray) current;
                if (beforeItems.Count != afterItems.Count) return $"{current.Path}: {beforeItems.Count} items in the file, {afterItems.Count} now";
                for (var i = 0; i < beforeItems.Count; i++)
                {
                    if (!JToken.DeepEquals(beforeItems[i], afterItems[i])) return FirstDifference(beforeItems[i], afterItems[i]);
                }
                break;
            default:
                return $"{current.Path}: {committed} in the file, {current} now";
        }
        return "the same";
    }

    /// <summary>
    /// What the website needs to know about the game
    /// </summary>
    private static JObject GameInfo()
    {
        var game = Game.instance.model;
        var bosses = new JObject();
        foreach (var boss in Enum.GetValues<BossType>())
        {
            var versions = new JObject();
            foreach (var elite in new[] {false, true})
            {
                var options = new BossOptions {Boss = boss, Elite = elite};
                versions[elite ? "elite" : "normal"] = new JArray(Enumerable.Range(1, TierMath.VanillaTiers).Select(tier =>
                {
                    var model = game.GetBloon(options.BossId(tier));
                    return new JObject
                    {
                        ["health"] = model.maxHealth,
                        ["speed"] = model.speed,
                        ["skulls"] = new JArray((SkullModifier.GetSkulls(model) ?? Array.Empty<float>()).Select(p => (object) p))
                    };
                }));
            }

            bosses[boss.ToString()] = versions;
        }

        var defaults = DailyChallengeModel.CreateDefaultEditorModel();
        var maps = new JObject();
        // The map lists' groups in the game, e.g. "Beginner", so the Studio can group its map list the same way (#97)
        var mapDifficulties = new JObject();
        // How far a boss walks on each, for the difficulty rating (#575); a map without one counts by its group
        var mapLengths = new JObject();
        foreach (var map in Il2CppAssets.Scripts.Data.GameData.Instance.mapSet.Maps.items)
        {
            if (map == null || string.IsNullOrEmpty(map.id)) continue;
            maps[map.id] = map.id.T();
            mapDifficulties[map.id] = map.difficulty.ToString();
            if (MapLengths.Of(map.id) is > 0 and var length) mapLengths[map.id] = length;
        }

        // Each tower's class, so the Studio can group the 45 towers like the game (#128): heroes, and ChosenPrimaryHero
        // with them, are "Hero"; the rest have the class of their base tower
        var towerSets = new JObject();
        foreach (var tower in defaults.towers.ToArray())
        {
            var model = tower.isHero ? null : game.towers.FirstOrDefault(t => t.baseId == tower.tower);
            towerSets[tower.tower] = tower.isHero ? "Hero" : model?.towerSet.ToString() ?? "Other";
        }

        // The towers that have a paragon, the only ones the Challenge Editor's paragon lock applies to (#128)
        var paragonTowers = new JArray(game.towers.Where(t => t.isParagon).Select(t => t.baseId).Distinct().OrderBy(id => id)
            .Select(id => (object) id));

        return new JObject
        {
            ["gameVersion"] = UnityEngine.Application.version,
            ["defaultChallenge"] = Neutral(SetupCode.ChallengeJson(defaults)),
            ["defaultOptions"] = SetupCode.OptionsJson(new BossOptions()),
            ["challengeFields"] = CodeFormat.ChallengeFields.DeepClone(),
            ["bosses"] = bosses,
            ["maps"] = maps,
            ["mapDifficulties"] = mapDifficulties,
            ["mapLengths"] = mapLengths,
            ["towers"] = new JObject(defaults.towers.ToArray().Select(tower => new JProperty(tower.tower, tower.tower.T()))),
            ["towerSets"] = towerSets,
            ["paragonTowers"] = paragonTowers,
            ["modes"] = new JObject(ChallengeLimits.Modes.Select(mode => new JProperty(mode, mode.T()))),
            ["difficulties"] = new JObject(ChallengeLimits.Difficulties.Select(d => new JProperty(d, d.T()))),
            ["unsupportedModes"] = new JArray(BossEditorSection.UnsupportedModes.Cast<object>()),
            ["limits"] = new JObject
            {
                ["maxCodeLength"] = SetupCode.MaxLength,
                ["maxJsonLength"] = SetupCode.MaxJsonLength,
                ["maxNameLength"] = ChallengeLimits.MaxNameLength,
                ["minMultiplier"] = ChallengeLimits.MinMultiplier,
                ["maxMultiplier"] = ChallengeLimits.MaxMultiplier,
                ["minBossSpeed"] = ChallengeLimits.MinBossSpeed,
                ["maxBossSpeed"] = ChallengeLimits.MaxBossSpeed,
                ["minBossHealth"] = ChallengeLimits.MinBossHealth,
                ["maxBossHealth"] = ChallengeLimits.MaxBossHealth,
                ["maxCash"] = ChallengeLimits.MaxCash,
                ["maxLives"] = ChallengeLimits.MaxLives,
                ["maxRevives"] = ChallengeLimits.MaxRevives,
                ["maxTowerCount"] = ChallengeLimits.MaxTowerCount,
                ["maxTiersUsed"] = ChallengeLimits.MaxTiersUsed,
                ["maxBlockedTiers"] = ChallengeLimits.MaxBlockedTiers,
                ["paragons"] = ParagonMath.Available
            }
        };
    }

    /// <summary>
    /// The colours of tiers 6 to 10 for every boss in the game, and how strong and fast their glow pulses, from
    /// <see cref="TierLook"/>
    /// </summary>
    private static JObject TierLookInfo()
    {
        static JArray Theme(string boss) => new(TierLook.Theme(boss).Select(color => (object) color.Hex));
        static double Round(float value) => Math.Round(value, 6);

        return new JObject
        {
            ["themes"] = new JObject(Enum.GetValues<BossType>().Select(boss => new JProperty(boss.ToString(), Theme(boss.ToString())))),
            // A name no boss has, for bosses the game adds later
            ["defaultTheme"] = Theme(""),
            ["tiers"] = new JArray(Enumerable.Range(TierMath.VanillaTiers + 1, TierLook.Steps).Select(tier => new JObject
            {
                ["tier"] = tier,
                ["glowAlpha"] = Round(TierLook.GlowAlpha(tier)),
                ["auraSize"] = Round(TierLook.AuraSize(tier)),
                ["auraAlpha"] = Round(TierLook.AuraAlpha(tier)),
                ["scale"] = Round(TierLook.Scale(tier)),
                ["pulseAmplitude"] = Round(TierLook.PulseAmplitude(tier)),
                ["pulsePeriod"] = Round(TierLook.PulsePeriod(tier))
            }))
        };
    }

    /// <summary>
    /// The game names a new challenge after the player ("name's Challenge"). A code without a name of its own gets the
    /// name of whoever opens it, so the website shows none, and the player's name never ends up in the repo. Every new
    /// challenge also gets a random seed, which codes always carry, so the default's seed is left out.
    /// </summary>
    private static JObject Neutral(JObject challenge)
    {
        challenge["name"] = "";
        challenge["seed"] = 0;
        return challenge;
    }

    /// <summary>
    /// As a code reads it back: cleaned, like a name the player typed. In Arabic the game's name is the player's
    /// with a space after it (#291).
    /// </summary>
    private static string PlayerDefaultName =>
        ChallengeLimits.CleanName(DailyChallengeModel.CreateDefaultEditorModel().name, "");

    /// <summary>
    /// The mod's example setups (<see cref="ExampleSetups"/>), in English, as codes the website lets players copy
    /// </summary>
    private static JArray Examples() => new(ExampleSetups.All.Select(example =>
    {
        var (options, dcm) = ExampleSetups.Build(example, english: true);
        return new JObject
        {
            ["name"] = example.EnglishName, ["description"] = example.EnglishDescription,
            ["code"] = SetupCode.Encode(options, dcm)
        };
    }));

    /// <summary>
    /// Codes with what the mod reads from them, for the website's tests
    /// </summary>
    private JObject Fixtures()
    {
        var readme = new StreamReader(typeof(WebDataTest).Assembly.GetManifestResourceStream("CustomBossChallenge.README.md")!)
            .ReadToEnd();
        var codes = Regex.Matches(readme, @"CBC\d:[A-Za-z0-9_-]+").Select(match => match.Value)
            .Concat(SetupCodeTest.OlderCodes)
            .Concat(Examples().Select(example => (string) example["code"]!))
            .Concat(new[]
            {
                // Values out of range, an unknown map and the setting older codes had
                SetupCode.Pack("{\"o\":{\"Tiers\":50,\"SkullCount\":-4,\"SpeedPerTier\":900,\"CustomSkulls\":\"5, 5, 120, x\"," +
                               "\"SkullMode\":\"Custom\"},\"c\":{\"map\":\"NoSuchMap\",\"name\":\" \\u0007 \"}}"),
                SetupCode.Pack("{\"o\":{\"Tiers\":7,\"ExtraTierHealth\":225},\"c\":{}}"),
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"995, 996, 1500\",\"Tiers\":6},\"c\":{}}"),
                // A boss per tier, with Random, a tier that follows the boss, extra tiers and tokens to clean up
                SetupCode.Pack("{\"o\":{\"Boss\":\"Vortex\",\"Tiers\":8,\"TierBosses\":" +
                               "\" lych,,RandomElite,12nonsense,PHAYZEelite,,DiamondbackElite\"},\"c\":{}}", SetupCode.Version3Prefix),
                // Each tier with its own speed and health, held to their range, on top of a hand made Boss Health
                SetupCode.Pack("{\"o\":{\"Boss\":\"Lych\",\"Tiers\":7,\"HealthPerTier\":20,\"TierBosses\":" +
                               "\"Bloonarius@150/50,LychElite@100/300,Random@80/100,@20/2000,Vortex@5000/1,,Diamondback@125/100\"}," +
                               "\"c\":{\"bloonModifiers\":{\"healthMultipliers\":{\"boss\":1.5}}}}", SetupCode.Version3Prefix),
                // Each tier with its own skulls, and tiers that keep their boss's own or the Skulls option
                SetupCode.Pack("{\"o\":{\"Tiers\":7,\"SkullMode\":\"EvenlySpaced\",\"SkullCount\":2,\"TierBosses\":" +
                               "\"Lych#4,BloonariusElite#0,Random#60%;30%,Vortex,DreadbloonElite#25;75%;junk,Phayze#99,Blastapopoulos#x\"}," +
                               "\"c\":{}}", SetupCode.Version3Prefix),
                // Boss Event Rounds, moved to other spawn rounds, and in Advanced Mode with each tier's own round
                SetupCode.Pack("{\"o\":{\"Boss\":\"Vortex\",\"BossEventRounds\":true,\"SpawnRounds\":\"30, 50\"},\"c\":{}}",
                    SetupCode.Version4Prefix),
                SetupCode.Pack("{\"o\":{\"BossEventRounds\":true,\"TierBosses\":\"Lych,Vortex\"},\"c\":{}}",
                    SetupCode.Version4Prefix),
                // Fields no player can set, wrong types, null and tricks, which the website must ignore like the mod
                // does (#108). NaN is left out: JSON.parse can't read it, and the mod refuses such a code too
                // (#113); MaliciousCodeTest covers it in the game.
                SetupCode.Pack("{\"o\":{},\"c\":{\"cashModifiers\":{\"popCashMultiplier\":0},\"roundSets\":[\"x\"]," +
                               "\"powers\":{\"$items\":{\"0\":{\"max\":99}}},\"__proto__\":{\"map\":\"Logs\"}," +
                               "\"$type\":\"Nope\",\"startRules\":null,\"map\":3,\"maxTowers\":2.5," +
                               "\"bloonModifiers\":{\"speedMultiplier\":-0.5,\"moabSpeedMultiplier\":\"2\",\"bossSpeedMultiplier\":1e30," +
                               "\"healthMultipliers\":null,\"allCamo\":1,\"allRegen\":true}}}"),
                SetupCode.Pack("{\"o\":{},\"c\":{\"maxParagons\":5.0,\"disableMK\":\"true\",\"disableSelling\":true," +
                               "\"towers\":{\"$items\":{\"1\":{\"tower\":\"SuperMonkey\",\"max\":3},\"01\":{\"max\":7}," +
                               "\"9999\":{\"max\":1}}},\"startRules\":{\"cash\":99999999999,\"lives\":12.0,\"round\":\"5\"}}}"),
                SetupCode.Pack("{\"o\":{},\"c\":{\"maxParagons\":40000,\"towers\":[{\"tower\":\"DartMonkey\",\"max\":4}," +
                               "{\"tower\":\"NoSuchTower\",\"max\":2},{\"max\":9},7]}}"),
                // The warnings before Play (#186), from the game's own boss models: a start round and tiers close
                // together; ten Elite tiers held to the health limit, some the same, in a very hard challenge; and
                // Boss Event Rounds in CHIMPS
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"40, 60, 80, 81, 100\"},\"c\":{\"startRules\":{\"round\":37}}}"),
                // A start before, on and after the first tier's round (#232, #480): only the one after it can't be played
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"40, 60\"},\"c\":{\"startRules\":{\"round\":39}}}"),
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"40, 60\"},\"c\":{\"startRules\":{\"round\":40}}}"),
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"40, 60\"},\"c\":{\"startRules\":{\"round\":41}}}"),
                // The default start round (-1) with a first tier on round 3 (#480)
                SetupCode.Pack("{\"o\":{\"SpawnRounds\":\"3, 23\"},\"c\":{}}"),
                SetupCode.Pack("{\"o\":{\"Boss\":\"Lych\",\"Elite\":true,\"Tiers\":10,\"HealthPerTier\":200,\"SpeedPerTier\":50}," +
                               "\"c\":{\"bloonModifiers\":{\"healthMultipliers\":{\"boss\":20}},\"disableSelling\":true," +
                               "\"startRules\":{\"lives\":1}}}", SetupCode.Version2Prefix),
                SetupCode.Pack("{\"o\":{\"BossEventRounds\":true,\"ChimpsRounds\":\"Earlier\"},\"c\":{\"mode\":\"Clicks\"}}",
                    SetupCode.Version4Prefix),
                // Every rule the website didn't show before (#167): blocked upgrades and a locked Paragon (Dart Monkey),
                // held to their range, a tower that isn't allowed at all (Bomb Shooter), the other multipliers, the
                // least rules and the on/off rules
                SetupCode.Pack("{\"o\":{},\"c\":{\"bloonModifiers\":{\"regrowRateMultiplier\":2.5}," +
                               "\"abilityCooldownReductionMultiplier\":0.5,\"removeableCostMultiplier\":250," +
                               "\"leastCashUsed\":5000,\"leastTiersUsed\":12,\"noContinues\":true,\"disableDoubleCash\":true," +
                               "\"disableFastTrack\":true,\"noInstaReward\":false,\"towers\":{\"$items\":{" +
                               "\"19\":{\"path1NumBlockedTiers\":2,\"path3NumBlockedTiers\":9,\"restrictParagon\":true}," +
                               "\"21\":{\"max\":0,\"path2NumBlockedTiers\":5}}}}}")
            })
            .Distinct()
            .ToList();

        var valid = new JArray();
        foreach (var code in codes)
        {
            Assert(SetupCode.TryDecode(code, out var options, out var dcm, out var problem, "WebDataTest"),
                $"Fixture code doesn't load: {problem}");
            valid.Add(new JObject
            {
                ["code"] = code,
                ["options"] = SetupCode.OptionsJson(options),
                ["challenge"] = Challenge(dcm!),
                ["spawnRounds"] = new JArray(options.EffectiveSpawnRounds.Cast<object>()),
                ["endRound"] = TierMath.EndRound(options.EffectiveSpawnRounds),
                ["tiers"] = new JArray(TierStrip.Values(options, dcm, Game.instance.model).Select(card => new JObject
                {
                    ["round"] = card.Round,
                    ["speed"] = Math.Round(card.Speed, 6),
                    ["healthFactor"] = Math.Round(card.HealthFactor, 6),
                    ["health"] = card.Shown,
                    ["capped"] = card.Capped,
                    ["skulls"] = card.Skulls
                })),
                ["skulls"] = new JArray((SkullStrip.Skulls(options).Percents ?? Array.Empty<float>()).Select(SkullStrip.Format).Cast<object>()),
                ["playProblem"] = BossEditorSection.PlayProblem(dcm!, options) is null ? null : "yes",
                // The difficulty rating under the Tier Preview (#263)
                ["difficulty"] = DifficultyRating.Stars(TierStrip.Facts(options, dcm, Game.instance.model)),
                // The warnings the Tier Preview shows, with what they name (#186)
                ["warnings"] = new JArray(SetupWarnings.Check(TierStrip.Facts(options, dcm, Game.instance.model)).Select(warning =>
                    new JObject
                    {
                        ["kind"] = warning.Kind.ToString(),
                        ["args"] = new JArray(warning.Args.Select(arg => arg is Enum value ? JToken.FromObject(value.ToString()) : JToken.FromObject(arg)))
                    }))
            });
        }

        var invalid = new JArray();
        foreach (var (code, why) in new (string, string)[]
                 {
                     ("", "empty"), ("hello", "not a code"), ("CBC9:abc", "too new"), ("CBC1:", "no data"),
                     ("CBC1:!!!!", "not base64"), ("CBC1:aGVsbG8", "not deflate"), (codes[0][..(codes[0].Length / 2)], "cut short"),
                     ("CBC1:" + new string('A', SetupCode.MaxLength), "too long"),
                     (SetupCode.Pack("[1, 2]"), "not an object"), (SetupCode.Pack("{\"o\": 1}"), "options aren't an object")
                 })
        {
            var ok = SetupCode.TryDecode(code, out _, out _, out var problem, "WebDataTest");
            invalid.Add(new JObject {["code"] = code, ["why"] = why, ["loads"] = ok, ["problem"] = problem.ToString()});
        }

        return new JObject {["valid"] = valid, ["invalid"] = invalid};
    }

    /// <summary>
    /// A default name the mod gave in the player's language (#279), as the website gives it: in English
    /// </summary>
    private static string EnglishDefaultName(string name)
    {
        if (name == BossMode.MixedName) return DefaultNameTexts.English.MixedName;
        foreach (var boss in Enum.GetValues<BossType>())
        {
            if (name == BossMode.DefaultName(boss)) return DefaultNames.For(DefaultNameTexts.English, boss.ToString());
            if (name == BossMode.DefaultName(boss, true)) return DefaultNames.For(DefaultNameTexts.English, boss.ToString(), true);
        }
        return name;
    }

    /// <summary>
    /// The challenge values the website shows, named like the challenge's own JSON
    /// </summary>
    private static JObject Challenge(DailyChallengeModel dcm)
    {
        var defaults = DailyChallengeModel.CreateDefaultEditorModel().towers.ToArray()
            .ToDictionary(tower => tower.tower, tower => tower.max);
        var modifiers = dcm.bloonModifiers;
        var health = modifiers.healthMultipliers;
        return new JObject
        {
            ["name"] = dcm.name == PlayerDefaultName ? "" : EnglishDefaultName(dcm.name),
            ["map"] = dcm.map,
            ["difficulty"] = dcm.difficulty,
            ["mode"] = dcm.mode,
            ["cash"] = dcm.startRules.cash,
            ["lives"] = dcm.startRules.lives,
            ["maxLives"] = dcm.startRules.maxLives,
            ["round"] = dcm.startRules.round,
            ["bossSpeed"] = Math.Round(modifiers.bossSpeedMultiplier, 6),
            ["bossHealth"] = Math.Round(health.boss, 6),
            ["bloonSpeed"] = Math.Round(modifiers.speedMultiplier, 6),
            ["moabSpeed"] = Math.Round(modifiers.moabSpeedMultiplier, 6),
            ["bloonHealth"] = Math.Round(health.bloons, 6),
            ["moabHealth"] = Math.Round(health.moabs, 6),
            ["regrowRate"] = Math.Round(modifiers.regrowRateMultiplier, 6),
            ["allCamo"] = modifiers.allCamo,
            ["allRegen"] = modifiers.allRegen,
            ["allFortified"] = modifiers.allFortified,
            ["maxParagons"] = dcm.maxParagons,
            ["maxTowers"] = dcm.maxTowers,
            ["disableMK"] = dcm.disableMK,
            ["disableSelling"] = dcm.disableSelling,
            ["disablePowers"] = dcm.disablePowers,
            // The rest of the rules the mod plays, which the website shows too (#167)
            ["noContinues"] = dcm.noContinues,
            ["disableDoubleCash"] = dcm.disableDoubleCash,
            ["disableFastTrack"] = dcm.disableFastTrack,
            ["noInstaReward"] = dcm.noInstaReward,
            ["abilityCooldown"] = Math.Round(dcm.abilityCooldownReductionMultiplier, 6),
            ["removableCost"] = Math.Round(dcm.removeableCostMultiplier, 6),
            ["leastCash"] = dcm.leastCashUsed,
            ["leastTiers"] = dcm.leastTiersUsed,
            ["towers"] = new JObject(dcm.towers.ToArray()
                .Where(tower => !defaults.TryGetValue(tower.tower, out var max) || max != tower.max)
                .Select(tower => new JProperty(tower.tower, tower.max))),
            // A new challenge blocks no upgrades and locks no Paragon
            ["blockedTiers"] = new JObject(dcm.towers.ToArray()
                .Where(tower => tower.path1NumBlockedTiers + tower.path2NumBlockedTiers + tower.path3NumBlockedTiers > 0)
                .Select(tower => new JProperty(tower.tower,
                    new JArray(tower.path1NumBlockedTiers, tower.path2NumBlockedTiers, tower.path3NumBlockedTiers)))),
            ["paragonLocked"] = new JArray(dcm.towers.ToArray().Where(tower => tower.restrictParagon).Select(tower => (object) tower.tower))
        };
    }
}
