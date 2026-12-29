using System.Globalization;

namespace CustomBossChallenge.Config;

/// <summary>
/// Numbers shown in the mod's own texts, written the same on every system culture (#172). The player's culture can
/// put U+00A0, U+202F or U+2019 between thousands and, with ICU, U+2212 before a negative number, which the game's
/// font may not have; the tier strip already writes its numbers like this.
/// </summary>
public static class ShownNumber
{
    /// <summary>A whole number, rounded, with a plain hyphen-minus: "-10", "250"</summary>
    public static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>With a comma between thousands, like the game's own cash: "12,345"</summary>
    public static string Grouped(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Three digits and a letter for a number that changes all the time: "950", "12.3K", "4.56M", "1.20B", "7.89T"</summary>
    public static string Short(double value)
    {
        // Rounded before the unit is picked, so 999,600 is "1.00M" and not "1000K"
        foreach (var (size, letter) in new[] {(1e3, "K"), (1e6, "M"), (1e9, "B"), (1e12, "T")})
        {
            if (value < 999.5 * size / 1e3) break;
            var scaled = value / size;
            if (scaled >= 999.5 && letter != "T") continue;
            return scaled.ToString(scaled < 9.995 ? "0.00" : scaled < 99.95 ? "0.0" : "0", CultureInfo.InvariantCulture) + letter;
        }
        return Whole(value);
    }

    /// <summary>A change per tier, with its sign: "+5", "-10", "0"</summary>
    public static string Signed(double value) => value > 0 ? "+" + Whole(value) : Whole(value);
}
