using System.Linq;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

public class FieldTextTests
{
    private static string Typed(string text) => string.Concat(text.Select(FieldText.Plain));

    [Theory]
    [InlineData("４０，６０，８０", "40,60,80")]
    [InlineData("４０、６０、　８０", "40,60, 80")]
    [InlineData("٤٠، ٦٠، ٨٠", "40, 60, 80")]
    [InlineData("۴۰، ۶۰", "40, 60")]
    [InlineData("７５％，５０．５％", "75%,50.5%")]
    [InlineData("٣٣٫٥٪", "33.5%")]
    [InlineData("40, 60; 80 abc æøå 漢字", "40, 60; 80 abc æøå 漢字")]
    public void Digits_and_commas_of_other_keyboards_become_the_plain_ones(string typed, string plain) =>
        Assert.Equal(plain, Typed(typed));

    [Fact]
    public void Spawn_rounds_typed_in_full_width_are_understood()
    {
        Assert.Equal("40, 60, 80", TierMath.NormalizeRounds(Typed("４０，６０，８０")));
        Assert.Equal("75, 50", SkullMath.NormalizeCustom(Typed("７５，５０"), ""));
    }

    [Fact]
    public void Plain_text_is_left_alone()
    {
        for (var c = '\0'; c < '\u0400'; c++) Assert.Equal(c, FieldText.Plain(c));
    }
}
