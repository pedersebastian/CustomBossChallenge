using System;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// A Debug build can say it is the release that comes next, so a boss mod made for it can run against the branch; a
/// Release build never does
/// </summary>
[Collection("CbcVersionVariable")]
public class CbcVersionPretendTests
{
    private static string? With(string? value)
    {
        var before = Environment.GetEnvironmentVariable(CbcApi.PretendVersionVariable);
        Environment.SetEnvironmentVariable(CbcApi.PretendVersionVariable, value);
        try { return CbcApi.CbcVersion; }
        finally { Environment.SetEnvironmentVariable(CbcApi.PretendVersionVariable, before); }
    }

    [Fact]
    public void Without_the_variable_it_is_the_mods_own_version()
    {
        Assert.Equal(ModHelperData.Version, With(null));
        Assert.Equal(ModHelperData.Version, With(""));
    }

    [Fact]
    public void Text_that_is_not_a_version_is_ignored()
    {
        Assert.Equal(ModHelperData.Version, With("next"));
    }

    [Fact]
    public void A_debug_build_takes_the_version_a_release_build_does_not()
    {
#if DEBUG
        Assert.Equal("99.0.0", With("99.0.0"));
#else
        Assert.Equal(ModHelperData.Version, With("99.0.0"));
#endif
    }
}
