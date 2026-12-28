using System;
using System.Globalization;
using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>What a boss saves with a round, as names and values</summary>
public class BossStateTests
{
    private static BossState Again(BossState state) => BossState.Read(state.ToString());

    [Fact]
    public void Every_kind_of_value_comes_back()
    {
        var read = Again(new BossState().Set("tier", 3).Set("stolen", 12345.678).Set("angry", true).Set("calm", false).Set("who", "Gwen"));
        Assert.Equal(3, read.Get("tier", 0));
        Assert.Equal(12345.678, read.Get("stolen", 0.0));
        Assert.True(read.Get("angry", false));
        Assert.False(read.Get("calm", true));
        Assert.Equal("Gwen", read.Get("who"));
    }

    [Theory]
    [InlineData("a;b=c%3B%")]
    [InlineData("%25;")]
    [InlineData("")]
    [InlineData("æøå 日本 = ;")]
    public void Any_text_and_name_comes_back(string text)
    {
        Assert.Equal(text, Again(new BossState().Set("x;=%", text)).Get("x;=%"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1|3|250|900")]
    [InlineData(";;;=;=5")]
    public void Something_else_is_an_empty_state(string? text)
    {
        var read = BossState.Read(text);
        Assert.True(read.IsEmpty);
        Assert.Equal(7, read.Get("tier", 7));
        Assert.Null(read.Get("tier"));
    }

    [Fact]
    public void A_value_that_cannot_be_read_is_the_default()
    {
        var read = BossState.Read("a=x;b=1.5;c=NaN;d=99999999999;e=2;f=1e99");
        Assert.Equal(4, read.Get("a", 4));
        Assert.Equal(4, read.Get("b", 4));
        Assert.Equal(4.0, read.Get("c", 4.0));
        Assert.Equal(4, read.Get("d", 4));
        Assert.True(read.Get("e", true));
        Assert.Equal(4f, read.Get("f", 4f));
    }

    [Fact]
    public void Numbers_do_not_depend_on_the_computers_language()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("nb-NO");
            var text = new BossState().Set("x", -1.5).Set("n", -3).ToString();
            Assert.Equal("x=-1.5;n=-3", text);
            Assert.Equal(-1.5, BossState.Read(text).Get("x", 0.0));
            Assert.Equal(-3, BossState.Read(text).Get("n", 0));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Setting_again_replaces_and_null_takes_away()
    {
        var state = new BossState().Set("a", 1).Set("a", 2);
        Assert.Equal("a=2", state.ToString());
        Assert.True(state.Set("a", null).IsEmpty);
        Assert.Equal("", state.ToString());
    }

    [Fact]
    public void A_timer_goes_on_with_the_time_it_had_left()
    {
        var timer = new BossTimer();
        timer.Start(1000, 10);
        var saved = Again(new BossState().Set("dash", timer, 1240).Set("off", new BossTimer(), 1240));

        var later = new BossTimer();
        saved.Restart("dash", later, 50);
        Assert.True(later.IsRunning);
        Assert.Equal(6, later.SecondsLeft(50));

        saved.Restart("off", later, 50);
        Assert.False(later.IsRunning);
    }

    [Fact]
    public void A_timer_saved_as_text_that_is_no_number_is_stopped()
    {
        var timer = new BossTimer();
        timer.Start(0, 5);
        BossState.Read("dash=soon").Restart("dash", timer, 0);
        Assert.False(timer.IsRunning);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void A_value_needs_a_name(string? name) => Assert.Throws<ArgumentException>(() => new BossState().Set(name!, 1));

    [Fact]
    public void A_number_is_saved_as_it_is() => Assert.Equal(0.1 + 0.2, Again(new BossState().Set("sum", 0.1 + 0.2)).Get("sum", 0.0));

    [Fact]
    public void A_timer_that_was_not_saved_is_left_as_it_is()
    {
        var timer = new BossTimer();
        timer.Start(0, 5);
        BossState.Read("other=1").Restart("dash", timer, 0);
        Assert.True(timer.IsRunning);
    }
}
