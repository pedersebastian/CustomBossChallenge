using CustomBossChallenge.Api.Testing;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>What <c>BossModTest.AssertEquals</c> says when two values differ</summary>
public class ComparedValuesTests
{
    [Theory]
    [InlineData(2, 1, "2, expected 1")]
    [InlineData(5f, 5, "5 (Single), expected 5 (Int32)")]
    [InlineData(null, "a", "null, expected \"a\"")]
    [InlineData("null", null, "\"null\", expected null")]
    [InlineData(1.5, 2, "1.5, expected 2")]
    public void It_says_both_values(object? actual, object? expected, string told) => Assert.Equal(told, ComparedValues.Tell(actual, expected));

    [Fact]
    public void Pairs_are_written_out() => Assert.Equal("(1, True), expected (2, True)", ComparedValues.Tell((1, true), (2, true)));
}
