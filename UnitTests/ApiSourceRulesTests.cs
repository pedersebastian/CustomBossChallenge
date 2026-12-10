using System;
using System.IO;
using System.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Rules about how the boss API's source is written, which no test of what it does would notice breaking: they read the
/// files. Each is a mistake that was made once.
/// </summary>
public class ApiSourceRulesTests
{
    private static string RepoFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "Api"))) folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException($"No Api folder above {AppContext.BaseDirectory}");
    }

    private static string[] ApiFiles() => Directory.GetFiles(Path.Combine(RepoFolder(), "Api"), "*.cs", SearchOption.AllDirectories);

    [Fact]
    public void There_are_api_files_to_read() => Assert.True(ApiFiles().Length > 10);

    /// <summary>
    /// The version a boss mod is held to is <c>CbcApi.CbcVersion</c>, which a Debug build can set with CBC_PRETEND_VERSION. A
    /// registration that read <c>ModHelperData.Version</c> itself turned the setting off for the one check it is for, and
    /// a boss with MinCbcVersion 2.17.0 was refused on a build of the branch that was to become 2.17.0.
    /// </summary>
    [Fact]
    public void Only_CbcApi_reads_the_version_of_the_mod()
    {
        var readers = ApiFiles()
            .Where(file => File.ReadAllText(file).Contains("ModHelperData.Version"))
            .Select(Path.GetFileName)
            .OrderBy(name => name)
            .ToArray();
        Assert.Equal(["CbcApi.cs"], readers);
    }
}
