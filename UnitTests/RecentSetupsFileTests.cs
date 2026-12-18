using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomBossChallenge.Persistence;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// RecentSetups.json (#261): the format, and a damaged file being copied before the next write, like SavedSetups.json
/// </summary>
public sealed class RecentSetupsFileTests : IDisposable
{
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), "CustomBossChallengeTest-" + Guid.NewGuid().ToString("N"));

    private readonly List<string> warnings = [];
    private string FilePath => Path.Combine(directory, "RecentSetups.json");

    public RecentSetupsFileTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, true);

    private RecentSetupsFile File() => new(FilePath, warnings.Add);

    private static string Entry(string name, string? code = null) =>
        $$"""{"Name": "{{name}}", "Code": "{{code ?? "CBC1:" + name.Replace(" ", "")}}", "Played": "2026-10-23T14:08:23Z"}""";

    private static string FileWith(params string[] entries) => $$"""{"Version": 1, "Setups": [{{string.Join(",", entries)}}]}""";

    private string[] Copies() => Directory.GetFiles(directory, "RecentSetups.json.*.broken");

    private static RecentSetup New(string name, string code) => new() {Name = name, Code = code, Played = DateTime.UtcNow};

    [Fact]
    public void A_missing_file_reads_as_empty()
    {
        var (setups, tooNew, unreadable) = File().Read();
        Assert.Empty(setups);
        Assert.False(tooNew);
        Assert.False(unreadable);
    }

    [Fact]
    public void The_setups_read_back_as_written_in_the_same_order()
    {
        var written = new[]
        {
            new RecentSetup {Name = "One", Code = "CBC2:abc", Played = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)},
            new RecentSetup {Name = "Two", Code = "CBC4:def", Played = new DateTime(2026, 6, 7, 8, 9, 10, DateTimeKind.Utc)}
        };

        var read = RecentSetupsFormat.Read(RecentSetupsFormat.Write(written)).Value!;

        Assert.Equal(written.Select(setup => (setup.Name, setup.Code, setup.Played)),
            read.Select(setup => (setup.Name, setup.Code, setup.Played.ToUniversalTime())));
    }

    [Fact]
    public void A_setup_without_a_code_and_a_code_listed_twice_are_left_out()
    {
        var text = FileWith(Entry("First", "CBC1:a"), """{"Name": "No code"}""", Entry("Again", "CBC1:a"), "null");

        var read = RecentSetupsFormat.Read(text);

        Assert.Equal(["First"], read.Value!.Select(setup => setup.Name));
        Assert.Equal(3, read.Changes.Count);
    }

    [Fact]
    public void A_setup_without_a_name_is_kept_since_the_code_is_what_counts()
    {
        var read = RecentSetupsFormat.Read(FileWith("""{"Code": "CBC1:a"}"""));
        Assert.Equal("CBC1:a", Assert.Single(read.Value!).Code);
        Assert.Empty(read.Changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"Version": 1, "Setups": 5}""")]
    [InlineData("[]")]
    public void A_file_that_is_not_a_list_of_setups_is_invalid(string text)
    {
        var read = RecentSetupsFormat.Read(text);
        // An empty file reads as no setups; the others can't be read at all
        Assert.Equal(text.Length == 0 ? FormatProblem.None : FormatProblem.Invalid, read.Problem);
    }

    [Fact]
    public void A_file_from_a_newer_version_is_left_alone()
    {
        System.IO.File.WriteAllText(FilePath, """{"Version": 99, "Setups": []}""");
        var file = File();

        var (setups, tooNew, _) = file.Read();
        file.Read();

        Assert.Empty(setups);
        Assert.True(tooNew);
        Assert.Single(warnings);
        Assert.Empty(Copies());
    }

    [Fact]
    public void A_damaged_setup_is_kept_in_a_copy_before_the_next_write()
    {
        var text = FileWith(Entry("Good one"), """{"Name": 5, "Code": 6, "Played": 7}""", Entry("Good two"));
        System.IO.File.WriteAllText(FilePath, text);
        var file = File();

        var (setups, _, _) = file.Read();
        Assert.Equal(["Good one", "Good two"], setups.Select(setup => setup.Name));
        setups.Insert(0, New("New one", "CBC1:new"));
        file.Write(setups);

        var copy = Assert.Single(Copies());
        Assert.Equal(text, System.IO.File.ReadAllText(copy));
        Assert.Equal(["New one", "Good one", "Good two"], file.Read().Setups.Select(setup => setup.Name));
    }

    [Fact]
    public void A_file_that_is_not_json_is_kept_in_a_copy_and_read_as_empty()
    {
        System.IO.File.WriteAllText(FilePath, "{{{ not json");
        var file = File();

        Assert.Empty(file.Read().Setups);

        Assert.Single(Copies());
        Assert.Single(warnings);
    }

    [Fact]
    public void A_file_that_another_program_has_locked_reads_as_unreadable_and_is_not_written_over()
    {
        System.IO.File.WriteAllText(FilePath, FileWith(Entry("Kept")));
        var file = File();

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.True(file.Read().Unreadable);
        }

        Assert.False(file.Read().Unreadable);
        Assert.Equal(["Kept"], file.Read().Setups.Select(setup => setup.Name));
    }
}
