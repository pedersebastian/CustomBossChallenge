using System.Linq;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>The numbers of a boss mod that "boss set" changes while the game runs</summary>
public class TunableValueTests
{
    private enum Mood { Calm, Angry }

    private static class Boss
    {
        [Tunable] internal static float Share = 0.1f;
        [Tunable] private static int Chicks { get; set; } = 3;
        [Tunable] public static bool Greedy = true;
        [Tunable] public static double Weight = 1.5;
        [Tunable] public static long Cash = 2000;
        [Tunable] public static string Shout = "Mine!";
        [Tunable] public static Mood Mood = Mood.Calm;
        internal static float NotMarked = 7;
        internal static int Has => Chicks;
    }

    private sealed class Wrong
    {
        [Tunable] public const float Built = 1;
        [Tunable] public static readonly float Once = 1;
        [Tunable] public float OfOne = 1;
        [Tunable] public static float Read => 1;
        [Tunable] public static object Thing = new();
    }

    private static TunableValue Of(string name) => TunableValue.In([typeof(Boss)], out _).Single(value => value.Name == name);

    [Fact]
    public void Those_with_the_attribute_are_found()
    {
        var found = TunableValue.In([typeof(Boss)], out var problems);
        Assert.Equal(["Cash", "Chicks", "Greedy", "Mood", "Share", "Shout", "Weight"], found.Select(value => value.Name));
        Assert.Equal("Boss.Cash", found[0].FullName);
        Assert.Empty(problems);
    }

    [Fact]
    public void One_that_cannot_be_changed_says_why()
    {
        Assert.Empty(TunableValue.In([typeof(Wrong)], out var problems));
        Assert.Equal(5, problems.Count);
        Assert.Contains("Wrong.Built is const: make it a static field", problems);
        Assert.Contains("Wrong.Once is readonly", problems);
        Assert.Contains("Wrong.OfOne isn't static", problems);
        Assert.Contains("Wrong.Read has no get and set", problems);
        Assert.Contains("Wrong.Thing is no number, true/false, text or enum", problems);
    }

    [Fact]
    public void It_is_changed_and_put_back()
    {
        var share = Of("Share");
        Assert.False(share.Changed);
        Assert.Null(share.Set("0.25"));
        Assert.Equal(0.25f, Boss.Share);
        Assert.Equal(("0.25", "0.1", true), (share.Text, share.FirstText, share.Changed));
        // Asked for again, it still knows what the code says
        Of("Share").Reset();
        Assert.Equal(0.1f, Boss.Share);
        Assert.False(share.Changed);
    }

    [Theory]
    [InlineData("Chicks", "5", "5")]
    [InlineData("Greedy", "FALSE", "false")]
    [InlineData("Weight", "-2.5", "-2.5")]
    [InlineData("Cash", "9000000000", "9000000000")]
    [InlineData("Shout", "a, b", "a, b")]
    [InlineData("Mood", "angry", "Angry")]
    public void Every_kind_is_read(string name, string text, string written)
    {
        var value = Of(name);
        Assert.Null(value.Set(text));
        Assert.Equal(written, value.Text);
        value.Reset();
        Assert.False(value.Changed);
    }

    [Theory]
    [InlineData("Share", "0,25", "decimals after a point")]
    [InlineData("Share", "NaN", "is no number")]
    [InlineData("Share", "1e99", "is no number")]
    [InlineData("Weight", "Infinity", "is no number")]
    [InlineData("Chicks", "1.5", "is no whole number")]
    [InlineData("Cash", "much", "is no whole number")]
    [InlineData("Greedy", "1", "is no true or false")]
    [InlineData("Mood", "7", "Calm, Angry")]
    public void What_does_not_fit_changes_nothing(string name, string text, string problem)
    {
        var value = Of(name);
        Assert.Contains(problem, value.Set(text));
        Assert.False(value.Changed);
    }
}
