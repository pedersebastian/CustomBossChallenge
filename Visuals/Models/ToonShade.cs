using System;
using System.Collections.Generic;
using System.Numerics;

namespace CustomBossChallenge.Visuals.Models;

/// <summary>
/// The game's way to draw: flat colours in three bands of light, and a dark line round everything. The game's own shaders aren't to be
/// had for a model of a mod, so the light of each corner is worked out here and looked up as a place in a small picture with the bands.
/// Kept free of the game's types for the unit tests.
/// </summary>
internal static class ToonShade
{
    /// <summary>Where the picture's bands begin, of 0 (turned away from the light) to 1 (straight at it)</summary>
    internal const float BaseFrom = 0.42f, LightFrom = 0.93f;

    /// <summary>How thick the line is, as a share of the model's size</summary>
    internal const float LineShare = 0.012f;

    /// <summary>The line's colour, as the game's</summary>
    internal static readonly Vector3 Line = new(0.09f, 0.07f, 0.11f);

    /// <summary>
    /// Where the light comes from in the boss's own axes when it faces this way: above it, a little from the left of the screen and from
    /// whoever looks. Step 0 faces the viewer, and each next one is turned further round with the clock, seen from above.
    /// </summary>
    internal static Vector3 ToLight(int step, int steps) =>
        Vector3.Transform(Vector3.Normalize(new Vector3(0.35f, 0.8f, 0.5f)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -step * MathF.Tau / steps));

    /// <summary>The step nearest to facing this many degrees away from the viewer</summary>
    internal static int StepOf(float degrees, int steps) => ((int) MathF.Round(degrees * steps / 360) % steps + steps) % steps;

    /// <summary>How lit something is that faces this way</summary>
    internal static float Lit(Vector3 normal, Vector3 toLight) => Math.Clamp(Vector3.Dot(normal, toLight) * 0.5f + 0.5f, 0, 1);

    /// <summary>The colour of a material where it is this lit</summary>
    internal static Vector3 ColorAt(Vector3 color, bool glows, float lit)
    {
        if (glows) return color;
        if (lit >= LightFrom) return Vector3.Lerp(color, Vector3.One, 0.2f);
        // Shadows are a little blue, as the game's are
        return lit >= BaseFrom ? color : color * new Vector3(0.62f, 0.6f, 0.7f);
    }

    /// <summary>
    /// Which way the line goes from each corner: out from all the faces that meet there together. A corner of a hard edge is there once for
    /// each face, and with their own normals the line would come apart.
    /// </summary>
    internal static Vector3[] Outwards(Vector3[] positions, Vector3[] normals)
    {
        var together = new Dictionary<(int, int, int), Vector3>();
        static (int, int, int) At(Vector3 position) => ((int) MathF.Round(position.X * 10000), (int) MathF.Round(position.Y * 10000), (int) MathF.Round(position.Z * 10000));
        for (var i = 0; i < positions.Length; i++)
        {
            var at = At(positions[i]);
            together[at] = together.GetValueOrDefault(at) + normals[i];
        }

        var outwards = new Vector3[positions.Length];
        for (var i = 0; i < positions.Length; i++)
        {
            var sum = together[At(positions[i])];
            outwards[i] = sum.LengthSquared() > 1e-6f ? Vector3.Normalize(sum) : normals[i];
        }

        return outwards;
    }
}
