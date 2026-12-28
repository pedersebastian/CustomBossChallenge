using System;
using System.Collections.Generic;
using System.Numerics;

namespace CustomBossChallenge.Visuals.Models;

/// <summary>
/// A 3D model with its animations, as <see cref="GlbFile"/> reads it: rigid parts that hang on each other, in Unity's axes. Kept free of
/// the game's types so the unit tests can use it; <see cref="BodyMeshes"/> makes the game's meshes from it.
/// </summary>
internal sealed class GlbModel
{
    /// <summary>Where a part is in the one it hangs on</summary>
    internal readonly record struct Pose(Vector3 Position, Quaternion Rotation, Vector3 Scale)
    {
        internal static readonly Pose None = new(Vector3.Zero, Quaternion.Identity, Vector3.One);

        internal static Pose Lerp(in Pose from, in Pose to, float share) => new(Vector3.Lerp(from.Position, to.Position, share),
            Quaternion.Slerp(from.Rotation, to.Rotation, share), Vector3.Lerp(from.Scale, to.Scale, share));

        internal Matrix4x4 Matrix => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Position);
    }

    /// <summary>A part of the model that moves as one; its parent always comes before it</summary>
    internal sealed class Part
    {
        internal string Name = "";
        internal int Parent = -1;
        internal Pose Rest = Pose.None;
        internal readonly List<Piece> Pieces = [];
    }

    /// <summary>The triangles of a part that share a material</summary>
    internal sealed class Piece
    {
        internal Vector3[] Positions = [], Normals = [];
        internal Vector2[]? Uvs;
        internal int[] Triangles = [];
        internal int Material;
    }

    /// <summary>What a piece looks like: a colour as the eye sees it (sRGB, 0 to 1), or a picture</summary>
    /// <param name="Image">The place in <see cref="Images"/>, or -1</param>
    /// <param name="Glows">Always as bright, as an eye or a flame: no light or shadow on it</param>
    internal sealed record Material(string Name, Vector3 Color, float Alpha, int Image, bool SeeThrough, bool Glows);

    /// <summary>An animation: what moves, and when</summary>
    internal sealed class Clip
    {
        internal string Name = "";
        internal float Seconds;
        internal readonly Dictionary<int, Track> Tracks = [];
    }

    /// <summary>How one part moves in an animation. What it doesn't say stays as the part is at rest.</summary>
    internal sealed class Track
    {
        internal Keys<Vector3>? Positions, Scales;
        internal Keys<Quaternion>? Rotations;

        internal Pose At(float time, in Pose rest) => new(Positions?.At(time, Vector3.Lerp) ?? rest.Position,
            Rotations?.At(time, Quaternion.Slerp) ?? rest.Rotation, Scales?.At(time, Vector3.Lerp) ?? rest.Scale);
    }

    internal sealed class Keys<T>(float[] times, T[] values, bool steps) where T : struct
    {
        internal float Last => times[^1];

        internal T At(float time, Func<T, T, float, T> between)
        {
            var next = Array.BinarySearch(times, time);
            if (next >= 0) return values[next];
            next = ~next;
            if (next == 0) return values[0];
            if (next == times.Length) return values[^1];
            return steps ? values[next - 1] : between(values[next - 1], values[next], (time - times[next - 1]) / (times[next] - times[next - 1]));
        }
    }

    internal readonly List<Part> Parts = [];
    internal readonly List<Material> Materials = [];

    /// <summary>The pictures in the file, as they are: PNG or JPEG</summary>
    internal readonly List<byte[]> Images = [];
    internal readonly Dictionary<string, Clip> Clips = new(StringComparer.OrdinalIgnoreCase);

    internal int IndexOf(string part) => Parts.FindIndex(there => string.Equals(there.Name, part, StringComparison.OrdinalIgnoreCase));

    /// <summary>Where each part is in the model when nothing moves</summary>
    internal Matrix4x4[] AtRest()
    {
        var all = new Matrix4x4[Parts.Count];
        for (var i = 0; i < all.Length; i++) all[i] = Parts[i].Rest.Matrix * (Parts[i].Parent >= 0 ? all[Parts[i].Parent] : Matrix4x4.Identity);
        return all;
    }

    /// <summary>The box round the model when nothing moves; parts with no size at rest, that an animation brings in, don't count</summary>
    internal (Vector3 Low, Vector3 High) Box()
    {
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        var rest = AtRest();
        for (var i = 0; i < Parts.Count; i++)
        {
            if (Math.Abs(rest[i].GetDeterminant()) < 1e-9f) continue;
            foreach (var piece in Parts[i].Pieces)
            {
                foreach (var position in piece.Positions)
                {
                    var at = Vector3.Transform(position, rest[i]);
                    (low, high) = (Vector3.Min(low, at), Vector3.Max(high, at));
                }
            }
        }

        return low.X > high.X ? (Vector3.Zero, Vector3.Zero) : (low, high);
    }
}
