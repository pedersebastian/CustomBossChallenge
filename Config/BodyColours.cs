using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Config;

/// <summary>
/// The colours a boss of another mod gives its host's body: from the dark parts to the light ones. Kept free of the game's types so
/// the unit tests can use it; <see cref="Visuals.BodyPainter"/> paints with it.
/// </summary>
internal static class BodyColours
{
    internal const int Fewest = 2, Most = 8;

    private static readonly Dictionary<(string Boss, bool Elite), byte[]> Own = new();

    /// <summary>Whether any boss has colours of its own</summary>
    internal static bool Any => Own.Count > 0;

    /// <summary>Hex codes that <see cref="Api.CbcApi.BodyColoursProblem"/> has nothing against; null takes them away</summary>
    internal static void Set(string boss, bool elite, IReadOnlyList<string>? colours)
    {
        if (colours == null) Own.Remove((boss, elite));
        else Own[(boss, elite)] = Ramp(colours.Select(TierColor.FromHex).ToArray());
    }

    /// <summary>The colour of each of the 256 lightnesses, as red, green and blue after each other, or null for the host's own look</summary>
    internal static byte[]? Of(string boss, bool elite) => Own.GetValueOrDefault((boss, elite));

    /// <summary>The colours evenly spread from the darkest to the lightest</summary>
    internal static byte[] Ramp(IReadOnlyList<TierColor> colours)
    {
        var ramp = new byte[256 * 3];
        for (var light = 0; light < 256; light++)
        {
            var at = light / 255f * (colours.Count - 1);
            var from = Math.Min((int) at, colours.Count - 2);
            var share = at - from;
            var (a, b) = (colours[from], colours[from + 1]);
            ramp[light * 3] = Mixed(a.R, b.R, share);
            ramp[light * 3 + 1] = Mixed(a.G, b.G, share);
            ramp[light * 3 + 2] = Mixed(a.B, b.B, share);
        }

        return ramp;
    }

    private static byte Mixed(float a, float b, float share) => (byte) Math.Round(Math.Clamp(a + (b - a) * share, 0, 1) * 255);

    /// <summary>How light a colour looks, 0 to 255: green the most and blue the least</summary>
    internal static int Lightness(byte red, byte green, byte blue) => (red * 77 + green * 151 + blue * 28) >> 8;
}
