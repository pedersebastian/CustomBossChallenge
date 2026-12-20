using System.Globalization;

namespace CustomBossChallenge.Config;

/// <summary>
/// Numbers from text a player or a code gives, read the way the website reads them (#480). .NET's own TryParse skips
/// NUL characters at the end, so "40\0" would be 40 in the game and nothing on the website.
/// </summary>
public static class StrictNumber
{
    public static bool TryInt(string? text, out int value)
    {
        value = 0;
        return text != null && !text.Contains('\0') &&
               int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryFloat(string? text, out float value)
    {
        value = 0;
        return text != null && !text.Contains('\0') &&
               float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
