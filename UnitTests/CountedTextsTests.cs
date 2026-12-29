using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// No text says "1 rounds" or "1 tiers" (#551): a number that can be 1 never stands right before a plural
/// </summary>
public class CountedTextsTests
{
    /// <summary>Texts whose number is never 1</summary>
    private static readonly string[] NeverOne =
    {
        "TooManySetups", // SavedSetupsStore.MaxSetups
        "CodeCopied", // the characters of a share code
        "TierAppearsIn" // one round has TierAppearsInOneRound
    };

    private static JObject Texts(string language)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Localization"))) dir = dir.Parent;
        var root = dir?.FullName ?? throw new DirectoryNotFoundException("Localization not found");
        return JObject.Parse(File.ReadAllText(Path.Combine(root, "Localization", language + ".json")));
    }

    [Fact]
    public void No_English_text_has_a_number_that_can_be_1_before_a_plural()
    {
        var wrong = Texts("English").Properties()
            .Where(text => !NeverOne.Contains(text.Name.Replace("CustomBossChallenge-", "")))
            .Where(text => Regex.IsMatch((string) text.Value!, @"\{\d\} ([a-z]+ )?(rounds|tiers|lives|skulls|setups|games|bosses|times|retries|seconds|minutes|characters)\b",
                RegexOptions.IgnoreCase))
            .Select(text => $"{text.Name}: {text.Value}");
        Assert.Empty(wrong);
    }

    [Theory]
    [InlineData("OutOfTimeEachTier", "Rounds to beat each tier: 1", 1)]
    [InlineData("OutOfTimeTier", "Rounds to beat tier 2: 1", 2, 1)]
    [InlineData("StartRoundClose", "The game starts on round 39, with little time before the first boss on round 40.", 39, 1, 40)]
    [InlineData("TierCount", "Tiers: 1", 1)]
    public void The_text_is_right_with_1(string key, string expected, params object[] args) =>
        Assert.Equal(expected, string.Format((string) Texts("English")["CustomBossChallenge-" + key]!, args));

    [Theory]
    [InlineData("UnfinishedGameQuestion")]
    [InlineData("UnfinishedGameLost")]
    public void An_unfinished_game_with_one_tier_is_told_right(string key) =>
        Assert.StartsWith("Your custom game My Lych (tiers: 1) was left on round 45",
            string.Format((string) Texts("English")["CustomBossChallenge-" + key]!, "My Lych", 45, 1));
}
