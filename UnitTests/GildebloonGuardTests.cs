using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// The boss API epic (#363) ends with Gildebloon (#25) as a mod of its own, and CBC not naming it outside its own files.
/// This is the ratchet: <see cref="Allowed"/> lists the files that still name it, outside the files called Gildebloon*,
/// and each slice of the epic shortens it. A new file that names Gildebloon fails, and so does a file that stopped (an
/// entry nothing needs is deleted, not left, or the list would not shrink). The list is empty when the epic is done.
/// <br/>
/// Scope: the C# and project files of the mod, its tests and Shared. Not the website (#374), the docs, the tools, the
/// Unity project, or worktrees and build output. The texts in Menus/Texts.cs and Localization/ are left to #372.
/// </summary>
public sealed class GildebloonGuardTests
{
    private static readonly string[] Allowed =
    [
        "Config/BossEventRounds.cs",
        "Config/BossList.cs",
        "Config/BossOptions.cs",
        "Config/BossRegistry.cs",
        "Config/ChimpsRoundSet.cs",
        "Config/ConfigApplier.cs",
        "Config/Experimental.cs",
        "Creator/BossMode.cs",
        "CustomBossChallenge.cs",
        "CustomBossChallenge.csproj",
        "Menus/BossEditorSection.cs",
        "Menus/MainMenuButton.cs",
        "Menus/Texts.cs",
        "Patches/ChallengePatches.cs",
        "Patches/MixedBosses.cs",
        "Patches/RankedVictoryPatches.cs",
        "Persistence/CodeFormat.cs",
        "Persistence/SetupCode.cs",
        "Settings.cs",
        "Shared/CustomBossChallenge.Shared.csproj",
        "Tests/BossCreatorTests.cs",
        "Tests/MixedBossCreatorTest.cs",
        "Tests/MixedBossTests.cs",
        "Tests/MysteryMapFxTests.cs",
        "Tests/OptionsTests.cs",
        "Tests/RoundDataTest.cs",
        "Tests/WebDataTest.cs",
        "UnitTests/BossListTests.cs",
        "UnitTests/BossRegistryTests.cs",
        "UnitTests/BossTypeTests.cs",
        "Visuals/BossHud.cs",
        "Visuals/BossPresentation.cs",
        "Visuals/MysteryMapFx.cs",
        "Visuals/MysteryMeshData.cs",
    ];

    private static readonly string[] SkippedFolders = ["bin", "obj", ".claude", ".git", "web", "docs", "tools", "UnityProject", "node_modules"];

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "CustomBossChallenge.csproj"))) folder = folder.Parent;
        return folder?.FullName ?? throw new FileNotFoundException("CustomBossChallenge.csproj not found above " + AppContext.BaseDirectory);
    }

    private static IEnumerable<string> NamingFiles()
    {
        var root = Root();
        var pending = new Stack<string>([root]);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            foreach (var sub in Directory.GetDirectories(folder))
            {
                if (!SkippedFolders.Contains(Path.GetFileName(sub), StringComparer.OrdinalIgnoreCase)) pending.Push(sub);
            }

            foreach (var file in Directory.GetFiles(folder))
            {
                var name = Path.GetFileName(file);
                if (!(name.EndsWith(".cs") || name.EndsWith(".csproj") || name.EndsWith(".props") || name.EndsWith(".targets"))) continue;
                if (name.StartsWith("Gildebloon", StringComparison.OrdinalIgnoreCase)) continue;
                if (File.ReadAllText(file).Contains("gildebloon", StringComparison.OrdinalIgnoreCase))
                {
                    yield return Path.GetRelativePath(root, file).Replace('\\', '/');
                }
            }
        }
    }

    [Fact]
    public void Only_the_listed_files_name_Gildebloon()
    {
        var naming = NamingFiles().ToHashSet();
        Assert.Empty(naming.Except(Allowed).OrderBy(file => file));
    }

    [Fact]
    public void Every_listed_file_still_names_it()
    {
        var naming = NamingFiles().ToHashSet();
        Assert.Empty(Allowed.Except(naming).OrderBy(file => file));
    }

    [Fact]
    public void No_patch_is_named_for_Gildebloon()
    {
        // The files called Gildebloon* are exempt from the scan above, which would hide a Harmony patch that names it: what
        // a boss does in a match goes through the boss API's hooks instead (#370)
        var patches = Directory.GetFiles(Path.Combine(Root(), "Patches"), "*.cs", SearchOption.AllDirectories);
        Assert.DoesNotContain(patches, file => Path.GetFileName(file).Contains("Gildebloon", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_list_has_no_duplicates()
    {
        Assert.Equal(Allowed.Length, Allowed.Distinct().Count());
    }
}
