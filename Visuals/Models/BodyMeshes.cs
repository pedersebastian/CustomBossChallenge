using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals.Models;

/// <summary>
/// A <see cref="GlbModel"/> as the game's meshes and materials, made at the main menu: making them in a match crashes the game. Colours
/// get the game's bands of light (<see cref="ToonShade"/>), worked out for each way the boss can face; a picture is shown as it is.
/// Everything but what can be seen through gets the dark line of the game's bloons.
/// </summary>
internal sealed class BodyMeshes : IDisposable
{
    /// <summary>For how many ways to face the light is worked out: every 30 degrees</summary>
    internal const int LightSteps = 12;

    private const int RampWidth = 64, RowHeight = 4;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), BaseMap = Shader.PropertyToID("_BaseMap"), Cull = Shader.PropertyToID("_Cull");

    /// <summary>A part's mesh, and which of its materials is the line round it (-1 for none)</summary>
    internal sealed record PartMesh(Mesh Mesh, Material[] Materials, int Line, Il2CppStructArray<Vector2>[] Lights);

    internal GlbModel Model { get; }

    /// <summary>For each part of the model, or null for one with nothing to see</summary>
    internal PartMesh?[] Parts { get; }

    /// <summary>How far it is across, in its own units: along or from side to side, whichever is more</summary>
    internal float Width { get; }

    internal int Vertices { get; private set; }

    private readonly List<Object> made = [];
    private readonly Material line;
    private int light;

    internal BodyMeshes(string name, GlbModel model)
    {
        Model = model;
        var (low, high) = model.Box();
        Width = Math.Max(0.0001f, Math.Max(high.X - low.X, high.Z - low.Z));
        var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("the game has no shader for it");
        var glass = Shader.Find("Sprites/Default") ?? unlit;
        var ramp = Keep(Ramp(model));
        var solid = Look(unlit, ramp, "colours");
        var seeThrough = Look(glass, ramp, "see-through", true);
        line = Look(unlit, null, "line");
        // The line is the inside of a skin a little outside the body: its own triangles are turned, and only their front is drawn
        line.SetFloat(Cull, (float) CullMode.Back);
        line.SetColor(BaseColor, new Color(ToonShade.Line.X, ToonShade.Line.Y, ToonShade.Line.Z));
        var pictures = model.Images.Select(Picture).ToArray();
        var withPicture = new Dictionary<int, Material>();
        var rest = model.AtRest();
        Parts = new PartMesh?[model.Parts.Count];
        for (var i = 0; i < Parts.Length; i++)
        {
            if (model.Parts[i].Pieces.Count == 0) continue;
            Parts[i] = Part($"{name} {model.Parts[i].Name}", model.Parts[i], rest[i], material =>
            {
                if (material < 0) return (solid, false, false);
                var look = model.Materials[material];
                if (look.Image < 0) return (look.SeeThrough ? seeThrough : solid, false, look.SeeThrough);
                if (!withPicture.TryGetValue(material, out var own))
                {
                    withPicture[material] = own = Look(look.SeeThrough ? glass : unlit, pictures[look.Image], look.Name, look.SeeThrough);
                }

                return (own, true, look.SeeThrough);
            });
        }
    }

    /// <summary>What it has, for the console: a name that is spelt wrong is the first thing to go wrong</summary>
    public override string ToString() => string.Join("\n",
        $"{Model.Parts.Count} parts, {Vertices} corners with the line round them, {Model.Images.Count} pictures",
        "Parts: " + string.Join(", ", Model.Parts.Select(part => part.Name)),
        "Animations: " + (Model.Clips.Count == 0
            ? "none. Blender only exports those that are on a track of their object: \"Push Down\" in the Action editor"
            : string.Join(", ", Model.Clips.Values.Select(clip => $"{clip.Name} ({clip.Seconds.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture)} s)"))));

    private T Keep<T>(T thing) where T : Object
    {
        thing.hideFlags = HideFlags.DontUnloadUnusedAsset;
        made.Add(thing);
        return thing;
    }

    private Material Look(Shader shader, Texture2D? texture, string name, bool seeThrough = false)
    {
        var look = Keep(new Material(shader) {name = $"CustomBossBody {name}"});
        if (texture != null)
        {
            look.mainTexture = texture;
            if (look.HasProperty(BaseMap)) look.SetTexture(BaseMap, texture);
        }

        if (look.HasProperty(BaseColor)) look.SetColor(BaseColor, Color.white);
        // A cape or a fin that is one sheet is seen from both sides, as in Blender
        if (look.HasProperty(Cull)) look.SetFloat(Cull, (float) CullMode.Off);
        if (seeThrough) look.renderQueue = (int) RenderQueue.Transparent;
        return look;
    }

    private Texture2D Picture(byte[] file)
    {
        var picture = Keep(new Texture2D(2, 2, TextureFormat.RGBA32, true));
        if (!ImageConversion.LoadImage(picture, Copy<byte, byte>(file), true)) throw new InvalidOperationException("a picture in it is neither PNG nor JPEG");
        return picture;
    }

    /// <summary>A row for each colour, from the shadow to the light; the last is for what has no material</summary>
    private static Texture2D Ramp(GlbModel model)
    {
        var rows = model.Materials.Count + 1;
        var pixels = new Color32[RampWidth * rows * RowHeight];
        for (var row = 0; row < rows; row++)
        {
            var look = row < model.Materials.Count ? model.Materials[row] : new GlbModel.Material("", new Num.Vector3(0.8f), 1, -1, false, false);
            for (var x = 0; x < RampWidth; x++)
            {
                var color = ToonShade.ColorAt(look.Color, look.Glows, (x + 0.5f) / RampWidth);
                var pixel = new Color(color.X, color.Y, color.Z, look.SeeThrough ? look.Alpha : 1);
                for (var y = 0; y < RowHeight; y++) pixels[(row * RowHeight + y) * RampWidth + x] = pixel;
            }
        }

        var ramp = new Texture2D(RampWidth, rows * RowHeight, TextureFormat.RGBA32, false) {filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp};
        ramp.SetPixels32(Copy<Color32, Color32>(pixels));
        ramp.Apply(false, true);
        return ramp;
    }

    private PartMesh Part(string name, GlbModel.Part part, Num.Matrix4x4 rest, Func<int, (Material Look, bool Picture, bool SeeThrough)> lookOf)
    {
        var positions = new List<Num.Vector3>();
        var normals = new List<Num.Vector3>();
        var triangles = new List<(Material Look, List<int> Corners)>();
        var solid = new List<int>();
        // Where each corner looks up its colour: its row of the ramp, or its place in a picture
        var places = new List<(float Row, Num.Vector2? Picture)>();
        var rows = Model.Materials.Count + 1;
        foreach (var piece in part.Pieces)
        {
            var (look, picture, seeThrough) = lookOf(piece.Material);
            var start = positions.Count;
            positions.AddRange(piece.Positions);
            normals.AddRange(piece.Normals);
            var row = ((piece.Material < 0 ? rows - 1 : piece.Material) + 0.5f) / rows;
            for (var i = 0; i < piece.Positions.Length; i++) places.Add((row, picture ? piece.Uvs?[i] ?? Num.Vector2.Zero : null));
            var corners = triangles.Find(there => there.Look == look).Corners;
            if (corners == null) triangles.Add((look, corners = []));
            corners.AddRange(piece.Triangles.Select(corner => corner + start));
            if (!seeThrough) solid.AddRange(piece.Triangles.Select(corner => corner + start));
        }

        var lights = LightsOf(normals, places, rest, solid.Count > 0);
        var lineAt = -1;
        if (solid.Count > 0)
        {
            var count = positions.Count;
            var size = MathF.Cbrt(Math.Abs(rest.GetDeterminant()));
            var thick = Width * ToonShade.LineShare / (size > 1e-3f ? size : 1);
            var outwards = ToonShade.Outwards(positions.ToArray(), normals.ToArray());
            for (var i = 0; i < count; i++) positions.Add(positions[i] + outwards[i] * thick);
            lineAt = triangles.Count;
            var turned = new List<int>(solid.Count);
            for (var i = 0; i < solid.Count; i += 3) turned.AddRange([solid[i] + count, solid[i + 2] + count, solid[i + 1] + count]);
            triangles.Add((line, turned));
        }

        Vertices += positions.Count;
        var mesh = Keep(new Mesh {name = name});
        if (positions.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = Copy<Num.Vector3, Vector3>(CollectionsMarshal.AsSpan(positions));
        mesh.uv = lights[0];
        mesh.subMeshCount = triangles.Count;
        for (var i = 0; i < triangles.Count; i++) mesh.SetTriangles(Copy<int, int>(CollectionsMarshal.AsSpan(triangles[i].Corners)), i);
        mesh.RecalculateBounds();
        return new PartMesh(mesh, triangles.Select(there => there.Look).ToArray(), lineAt, lights);
    }

    private static Il2CppStructArray<Vector2>[] LightsOf(List<Num.Vector3> normals, List<(float Row, Num.Vector2? Picture)> places, Num.Matrix4x4 rest, bool line)
    {
        var facing = normals.Select(normal => Num.Vector3.TransformNormal(normal, rest) is var turned && turned.LengthSquared() > 1e-12f ? Num.Vector3.Normalize(turned) : normal).ToArray();
        var all = new Il2CppStructArray<Vector2>[LightSteps];
        var uvs = new Num.Vector2[facing.Length * (line ? 2 : 1)];
        for (var step = 0; step < LightSteps; step++)
        {
            var toLight = ToonShade.ToLight(step, LightSteps);
            for (var i = 0; i < facing.Length; i++) uvs[i] = places[i].Picture ?? new Num.Vector2(ToonShade.Lit(facing[i], toLight), places[i].Row);
            all[step] = Copy<Num.Vector2, Vector2>(uvs);
        }

        return all;
    }

    /// <summary>The game's array of the same numbers, copied in one go: one by one through the interop takes seconds for a big model</summary>
    private static Il2CppStructArray<TTo> Copy<TFrom, TTo>(ReadOnlySpan<TFrom> from) where TFrom : unmanaged where TTo : unmanaged
    {
        var to = new Il2CppStructArray<TTo>(from.Length);
        MemoryMarshal.Cast<TFrom, TTo>(from).CopyTo(to.AsSpan());
        return to;
    }

    private static Il2CppStructArray<TTo> Copy<TFrom, TTo>(TFrom[] from) where TFrom : unmanaged where TTo : unmanaged => Copy<TFrom, TTo>(from.AsSpan());

    /// <summary>Keeps the light where it is on the screen as the boss turns</summary>
    internal void Light(int step)
    {
        if (step == light) return;
        light = step;
        foreach (var part in Parts)
        {
            if (part != null) part.Mesh.uv = part.Lights[step];
        }
    }

    public void Dispose()
    {
        foreach (var thing in made)
        {
            if (thing != null) Object.Destroy(thing);
        }

        made.Clear();
    }
}
