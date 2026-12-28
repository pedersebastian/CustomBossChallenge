using System;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// What a DLL uses of the boss API against the lowest version it says it runs on. This DLL stands in for a boss mod: it uses
/// <see cref="BossTimer"/>, which is old, and <see cref="BossState"/>, which came with 2.19.0
/// </summary>
public class ApiUseTests
{
    private static string? ProblemOf(string? min, IReadOnlyDictionary<string, Version>? since = null) =>
        ApiUse.Problem(typeof(ApiUseTests).Assembly, min, since ?? ApiUse.Members);

    private static Dictionary<string, Version> Since(params string[] lines) => ApiUse.Read(string.Join("\n", lines));

    [Fact]
    public void Something_newer_than_the_version_asked_for_is_named()
    {
        var problem = ProblemOf("2.18.0", Since("2.18.0 T:CustomBossChallenge.Api.BossTimer", "2.19.0 T:CustomBossChallenge.Api.BossState"));
        Assert.Equal("MinCbcVersion is 2.18.0, but the mod uses what came with 2.19.0: BossState. Set MinCbcVersion to \"2.19.0\", " +
                     "or players with an older version get errors in a match.", problem);
    }

    [Theory]
    [InlineData("2.19.0")]
    [InlineData("3.0.0")]
    public void A_new_enough_version_is_fine(string min) => Assert.Null(ProblemOf(min));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("junk")]
    public void Without_a_version_everything_is_newer(string? min) => Assert.Contains("BossTimer", ProblemOf(min, Since("2.18.0 T:CustomBossChallenge.Api.BossTimer"))!);

    [Fact]
    public void An_overload_is_told_from_the_others()
    {
        // Used below; one with a double isn't there at all
        Assert.Null(ProblemOf("2.18.0", Since("2.19.0 M:CustomBossChallenge.Api.BossTimer.Start(System.Int64,System.Double)")));
        Assert.Contains("BossTimer.Start", ProblemOf("2.18.0", Since("2.19.0 M:CustomBossChallenge.Api.BossTimer.Start(System.Int64,System.Single)"))!);
        new BossTimer().Start(0L, 1f);
    }

    [Fact]
    public void Names_are_counted_past_five()
    {
        var since = ApiUse.Members.Keys.Where(id => id.StartsWith("M:CustomBossChallenge.Api.Boss")).ToDictionary(id => id, _ => new Version(9, 0, 0));
        Assert.Matches("and [0-9]+ more", ProblemOf("2.18.0", since)!);
    }

    [Fact]
    public void The_list_is_read() => Assert.True(ApiUse.Members.Count > 250 && ApiUse.Members.Values.Contains(new Version(2, 18, 0)));
}
