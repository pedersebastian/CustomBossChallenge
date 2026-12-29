using System;
using System.IO;
using System.Text;
using CustomBossChallenge.Persistence;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// The mod's files are written whole or not at all: missing folders are created, old contents are fully replaced,
/// and a write that fails leaves the old file as it was
/// </summary>
public sealed class SafeFileTests : IDisposable
{
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), "CustomBossChallengeTest-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(directory, "Nested", "Deeper", "Setup.json");

    public void Dispose()
    {
        if (!Directory.Exists(directory)) return;
        foreach (var file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(directory, true);
    }

    [Fact]
    public void Creates_missing_folders_and_leaves_only_the_file()
    {
        SafeFile.WriteAllText(FilePath, "{\"Version\":1}");

        Assert.Equal("{\"Version\":1}", File.ReadAllText(FilePath));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }

    [Fact]
    public void Writes_the_whole_text_as_UTF8_without_a_byte_order_mark()
    {
        var text = "Ærlig talt: 漢字 " + new string('x', 200_000);
        SafeFile.WriteAllText(FilePath, text);

        Assert.Equal(text, File.ReadAllText(FilePath));
        Assert.Equal(Encoding.UTF8.GetBytes(text), File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void Shorter_text_replaces_longer_text_completely()
    {
        SafeFile.WriteAllText(FilePath, new string('x', 5000));

        SafeFile.WriteAllText(FilePath, "short");

        Assert.Equal("short", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("Ærlig boss – 日本語 – Ünïcödé 🎈")]
    [InlineData("")]
    public void Any_text_comes_back_unchanged(string text)
    {
        SafeFile.WriteAllText(FilePath, text);

        Assert.True(File.Exists(FilePath));
        Assert.Equal(text, File.ReadAllText(FilePath, Encoding.UTF8));
    }

    [Fact]
    public void A_temporary_file_left_by_a_crash_is_replaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath + ".tmp", "half written");

        SafeFile.WriteAllText(FilePath, "fresh");

        Assert.Equal("fresh", File.ReadAllText(FilePath));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void A_file_in_use_keeps_its_old_contents()
    {
        // Only Windows stops a file that is open elsewhere from being replaced
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Files in use can be replaced on this system");
        SafeFile.WriteAllText(FilePath, "old");

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Record.Exception(() => SafeFile.WriteAllText(FilePath, "new"));
            Assert.True(error is IOException or UnauthorizedAccessException, $"Got {error?.GetType().Name ?? "no error"}");
        }

        Assert.Equal("old", File.ReadAllText(FilePath));
    }

    [Fact]
    public void A_read_only_file_keeps_its_old_contents_and_no_temporary_file_is_left()
    {
        // Only Windows stops a read only file from being replaced
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Read only files can be replaced on this system");
        SafeFile.WriteAllText(FilePath, "old");
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        for (var i = 0; i < 2; i++)
        {
            var error = Record.Exception(() => SafeFile.WriteAllText(FilePath, "new"));
            Assert.True(error is IOException or UnauthorizedAccessException, $"Got {error?.GetType().Name ?? "no error"}");
            Assert.False(File.Exists(FilePath + ".tmp"), "The temporary file was left behind (#230)");
        }

        Assert.Equal("old", File.ReadAllText(FilePath));
    }

    [Fact]
    public void A_write_that_fails_half_way_leaves_the_old_file_and_no_temporary_one()
    {
        SafeFile.WriteAllText(FilePath, "old");

        var error = Record.Exception(() => SafeFile.Write(FilePath, stream =>
        {
            stream.Write(new byte[10]);
            throw new IOException("There is not enough space on the disk");
        }));

        Assert.IsType<IOException>(error);
        Assert.Equal("old", File.ReadAllText(FilePath));
        Assert.False(File.Exists(FilePath + ".tmp"), "The half written file takes the space the player needs");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void What_another_program_is_in_the_way_of_for_a_moment_is_tried_again(int failures, bool works)
    {
        var waits = 0;
        var calls = 0;
        int Read() => ++calls <= failures ? throw new UnauthorizedAccessException() : calls;

        if (works) Assert.Equal(failures + 1, SafeFile.Retry(Read, () => waits++));
        else Assert.Throws<UnauthorizedAccessException>(() => SafeFile.Retry(Read, () => waits++));
        Assert.Equal(Math.Min(failures, 2), waits);
    }

    [Fact]
    public void Other_errors_are_not_tried_again()
    {
        var calls = 0;
        Assert.Throws<InvalidOperationException>(() => SafeFile.Retry<int>(() =>
        {
            calls++;
            throw new InvalidOperationException();
        }, () => { }));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void A_file_where_the_folder_should_be_throws_without_writing_elsewhere()
    {
        Directory.CreateDirectory(directory);
        var blocker = Path.Combine(directory, "Blocker");
        File.WriteAllText(blocker, "a file, not a folder");

        Assert.ThrowsAny<IOException>(() => SafeFile.WriteAllText(Path.Combine(blocker, "Setup.json"), "text"));

        Assert.Equal("a file, not a folder", File.ReadAllText(blocker));
        Assert.Single(Directory.GetFileSystemEntries(directory));
    }
}
