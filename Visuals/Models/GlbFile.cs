using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CustomBossChallenge.Visuals.Models;

/// <summary>
/// Reads a .glb file (glTF 2.0 in one file), which Blender and other programs export: parts, colours, pictures and animations. What it
/// can't show is refused with a text that says what to do about it, as whoever reads it has just made the model.
/// </summary>
internal static class GlbFile
{
    private const uint Magic = 0x46546C67, JsonChunk = 0x4E4F534A, BinaryChunk = 0x004E4942;

    /// <summary>More than this takes long to draw and to light, and no boss needs it: a few hundred pixels on the screen</summary>
    internal const int MostVertices = 200_000;

    internal static GlbModel Read(byte[] file)
    {
        var (json, binary) = Chunks(file);
        try
        {
            return new Reader(json, binary).Read();
        }
        catch (Exception e) when (e is JsonException or InvalidCastException or ArgumentException or FormatException or OverflowException or NullReferenceException
                                      or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"The file is damaged: {e.Message}", e);
        }
    }

    private static (JObject Json, ArraySegment<byte> Binary) Chunks(byte[] file)
    {
        if (file.Length < 20 || BitConverter.ToUInt32(file, 0) != Magic)
            throw new InvalidDataException("It isn't a .glb file: export it as \"glTF Binary (.glb)\"");
        if (BitConverter.ToUInt32(file, 4) != 2) throw new InvalidDataException("Only version 2 of glTF can be read");
        JObject? json = null;
        var binary = ArraySegment<byte>.Empty;
        for (long at = 12; at + 8 <= file.Length;)
        {
            var (length, kind) = (BitConverter.ToUInt32(file, (int) at), BitConverter.ToUInt32(file, (int) at + 4));
            if (at + 8 + length > file.Length) throw new InvalidDataException("The file is cut off");
            if (kind == JsonChunk) json ??= Parse(Encoding.UTF8.GetString(file, (int) at + 8, (int) length));
            else if (kind == BinaryChunk && binary.Count == 0) binary = new ArraySegment<byte>(file, (int) at + 8, (int) length);
            at += 8 + length;
        }

        return (json ?? throw new InvalidDataException("The file has no model in it"), binary);
    }

    private static JObject Parse(string text)
    {
        try
        {
            return JObject.Parse(text);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"The file is damaged: {e.Message}", e);
        }
    }

    private sealed class Reader(JObject json, ArraySegment<byte> binary)
    {
        private readonly GlbModel model = new();

        /// <summary>The part of each node of the file</summary>
        private readonly Dictionary<int, int> partOf = [];
        private int vertices;

        internal GlbModel Read()
        {
            // Lights are only told about; the rest would leave out something that can be seen
            var needs = List("extensionsRequired").Select(name => (string) name!).Where(name => name is not ("KHR_materials_unlit" or "KHR_lights_punctual")).ToArray();
            if (needs.Length > 0) throw new InvalidDataException($"The model needs {string.Join(", ", needs)}: turn compression off in the export");
            if (List("skins").Count > 0)
                throw new InvalidDataException("The model has a skeleton, which can't be shown: parent each part to a bone's place (an Empty) and animate those");

            foreach (var image in List("images")) model.Images.Add(Image(image));
            foreach (var material in List("materials")) model.Materials.Add(Material(material));
            var nodes = List("nodes");
            var scenes = List("scenes");
            var roots = scenes.Count > 0 ? (scenes[Int(json["scene"], 0)]["nodes"] as JArray)?.Select(node => (int) node).ToArray() ?? [] : [];
            foreach (var root in roots) AddNode(nodes, root, -1);
            if (model.Parts.All(part => part.Pieces.Count == 0)) throw new InvalidDataException("The model has nothing to show: no mesh in its scene");
            foreach (var clip in List("animations")) AddClip(clip);
            return model;
        }

        private JArray List(string name) => json[name] as JArray ?? [];

        private static int Int(JToken? token, int otherwise) => token == null ? otherwise : (int) token;

        private static float[]? Floats(JToken? token) => (token as JArray)?.Select(number => (float) number).ToArray();

        private void AddNode(JArray nodes, int index, int parent)
        {
            if (partOf.ContainsKey(index)) throw new InvalidDataException("The file is damaged: a part hangs on two others");
            var node = nodes[index];
            var part = new GlbModel.Part {Name = (string?) node["name"] ?? $"Part{index}", Parent = parent, Rest = PoseOf(node)};
            partOf[index] = model.Parts.Count;
            model.Parts.Add(part);
            if (node["mesh"] is { } mesh)
            {
                foreach (var piece in (JArray) List("meshes")[(int) mesh]["primitives"]!)
                {
                    if (Piece(piece, part.Name) is { } read) part.Pieces.Add(read);
                }
            }

            var at = partOf[index];
            foreach (var child in node["children"] as JArray ?? []) AddNode(nodes, (int) child, at);
        }

        private static GlbModel.Pose PoseOf(JToken node)
        {
            if (Floats(node["matrix"]) is {Length: 16} m)
            {
                var matrix = new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
                return Matrix4x4.Decompose(matrix, out var size, out var turn, out var place)
                    ? new GlbModel.Pose(Mirrored(place), Mirrored(turn), size)
                    : GlbModel.Pose.None with {Scale = Vector3.Zero};
            }

            return new GlbModel.Pose(Floats(node["translation"]) is {Length: 3} t ? Mirrored(new Vector3(t[0], t[1], t[2])) : Vector3.Zero,
                Floats(node["rotation"]) is {Length: 4} r ? Mirrored(Quaternion.Normalize(new Quaternion(r[0], r[1], r[2], r[3]))) : Quaternion.Identity,
                Floats(node["scale"]) is {Length: 3} s ? new Vector3(s[0], s[1], s[2]) : Vector3.One);
        }

        /// <summary>glTF's x is to the left where Unity's is to the right, so everything is mirrored, and its triangles turned the other way</summary>
        private static Vector3 Mirrored(Vector3 at) => at with {X = -at.X};

        private static Quaternion Mirrored(Quaternion turn) => new(turn.X, -turn.Y, -turn.Z, turn.W);

        private GlbModel.Piece? Piece(JToken piece, string part)
        {
            // Points and lines have no surface
            if (Int(piece["mode"], 4) != 4) return null;
            if (piece["targets"] is JArray {Count: > 0})
                throw new InvalidDataException($"{part} has shape keys, which can't be shown: apply them, or animate the size and place of parts instead");
            var attributes = piece["attributes"]!;
            if (attributes["POSITION"] is not { } position) return null;
            var positions = Vectors((int) position);
            vertices += positions.Length;
            if (vertices > MostVertices) throw new InvalidDataException($"The model has more than {MostVertices:N0} corners: a boss is small on the screen, so make it simpler");
            var corners = piece["indices"] is { } list ? Numbers((int) list, 1).Select(number => (int) number).ToArray() : Enumerable.Range(0, positions.Length).ToArray();
            if (corners.Length % 3 != 0 || corners.Any(corner => corner < 0 || corner >= positions.Length)) throw new InvalidDataException($"The file is damaged: the triangles of {part}");
            for (var i = 0; i < corners.Length; i += 3) (corners[i + 1], corners[i + 2]) = (corners[i + 2], corners[i + 1]);
            Vector2[]? uvs = null;
            if (attributes["TEXCOORD_0"] is { } uv)
            {
                // From the picture's top in glTF, and from its bottom in Unity
                var numbers = Numbers((int) uv, 2);
                uvs = Enumerable.Range(0, numbers.Length / 2).Select(i => new Vector2(numbers[2 * i], 1 - numbers[2 * i + 1])).ToArray();
                if (uvs.Length != positions.Length) throw new InvalidDataException($"The file is damaged: the picture's place on {part}");
            }

            var normals = attributes["NORMAL"] is { } normal ? Vectors((int) normal) : NormalsOf(positions, corners);
            if (normals.Length != positions.Length) throw new InvalidDataException($"The file is damaged: the normals of {part}");
            return new GlbModel.Piece {Positions = positions, Normals = normals, Uvs = uvs, Triangles = corners, Material = Int(piece["material"], -1)};
        }

        /// <summary>For a file without them: each corner faces as its triangles do together</summary>
        private static Vector3[] NormalsOf(Vector3[] positions, int[] corners)
        {
            var normals = new Vector3[positions.Length];
            for (var i = 0; i < corners.Length; i += 3)
            {
                var (a, b, c) = (corners[i], corners[i + 1], corners[i + 2]);
                // Unity's triangles go round with the clock, seen from outside
                var face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                normals[a] += face;
                normals[b] += face;
                normals[c] += face;
            }

            for (var i = 0; i < normals.Length; i++) normals[i] = normals[i].LengthSquared() > 0 ? Vector3.Normalize(normals[i]) : Vector3.UnitY;
            return normals;
        }

        private Vector3[] Vectors(int accessor)
        {
            var numbers = Numbers(accessor, 3);
            var vectors = new Vector3[numbers.Length / 3];
            for (var i = 0; i < vectors.Length; i++) vectors[i] = Mirrored(new Vector3(numbers[3 * i], numbers[3 * i + 1], numbers[3 * i + 2]));
            return vectors;
        }

        private ArraySegment<byte> View(int index)
        {
            var view = List("bufferViews")[index];
            if (Int(view["buffer"], 0) != 0 || List("buffers")[0]["uri"] != null)
                throw new InvalidDataException("The model has files of its own beside it: export it as \"glTF Binary (.glb)\"");
            return binary.Slice(Int(view["byteOffset"], 0), (int) view["byteLength"]!);
        }

        private float[] Numbers(int index, int each)
        {
            var accessor = List("accessors")[index];
            if (accessor["sparse"] != null) throw new InvalidDataException("The model has sparse data, which can't be read: turn compression off in the export");
            var wide = (string?) accessor["type"] switch {"SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => 0};
            if (wide != each) throw new InvalidDataException($"The file is damaged: {wide} numbers where {each} belong");
            var count = checked((int) accessor["count"]! * each);
            if (accessor["bufferView"] == null) return new float[count];
            var bytes = View((int) accessor["bufferView"]!);
            var kind = (int) accessor["componentType"]!;
            var size = kind switch {5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw new InvalidDataException($"The file is damaged: numbers of kind {kind}")};
            var start = Int(accessor["byteOffset"], 0);
            var stride = Int(List("bufferViews")[(int) accessor["bufferView"]!]["byteStride"], size * each);
            var normalized = (bool?) accessor["normalized"] == true;
            var span = bytes.AsSpan();
            var numbers = new float[count];
            for (var i = 0; i < count; i++)
            {
                var at = span[(start + i / each * stride + i % each * size)..];
                numbers[i] = kind switch
                {
                    5120 => normalized ? Math.Max((sbyte) at[0] / 127f, -1) : (sbyte) at[0],
                    5121 => normalized ? at[0] / 255f : at[0],
                    5122 => normalized ? Math.Max(BitConverter.ToInt16(at) / 32767f, -1) : BitConverter.ToInt16(at),
                    5123 => normalized ? BitConverter.ToUInt16(at) / 65535f : BitConverter.ToUInt16(at),
                    5125 => BitConverter.ToUInt32(at),
                    _ => BitConverter.ToSingle(at)
                };
            }

            return numbers;
        }

        private byte[] Image(JToken image) => image["bufferView"] is { } view
            ? View((int) view).ToArray()
            : throw new InvalidDataException("A picture of the model isn't in the file: export it as \"glTF Binary (.glb)\"");

        private GlbModel.Material Material(JToken material)
        {
            var surface = material["pbrMetallicRoughness"];
            var color = Floats(surface?["baseColorFactor"]) is {Length: 4} own ? own : [1, 1, 1, 1];
            var image = surface?["baseColorTexture"]?["index"] is { } texture ? Int(List("textures")[(int) texture]["source"], -1) : -1;
            var glow = Floats(material["emissiveFactor"]) is {Length: 3} light ? new Vector3(light[0], light[1], light[2]) : Vector3.Zero;
            var strength = (float?) material["extensions"]?["KHR_materials_emissive_strength"]?["emissiveStrength"] ?? 1;
            var glows = glow.LengthSquared() * strength > 0 || material["extensions"]?["KHR_materials_unlit"] != null;
            var shown = glow.LengthSquared() * strength > 0 ? glow * MathF.Min(strength, 1 / MathF.Max(glow.X, MathF.Max(glow.Y, glow.Z))) : new Vector3(color[0], color[1], color[2]);
            return new GlbModel.Material((string?) material["name"] ?? "", new Vector3(Seen(shown.X), Seen(shown.Y), Seen(shown.Z)), Math.Clamp(color[3], 0, 1), image,
                (string?) material["alphaMode"] == "BLEND", glows);
        }

        /// <summary>glTF's colours are amounts of light; a screen's are as the eye sees them</summary>
        private static float Seen(float light) => Math.Clamp(light <= 0.0031308f ? light * 12.92f : 1.055f * MathF.Pow(light, 1 / 2.4f) - 0.055f, 0, 1);

        private void AddClip(JToken animation)
        {
            var clip = new GlbModel.Clip {Name = (string?) animation["name"] ?? $"Animation{model.Clips.Count}"};
            var samplers = (JArray) animation["samplers"]!;
            foreach (var channel in (JArray) animation["channels"]!)
            {
                if (channel["target"]?["node"] is not { } node || !partOf.TryGetValue((int) node, out var part)) continue;
                var sampler = samplers[(int) channel["sampler"]!];
                var kind = (string?) sampler["interpolation"] ?? "LINEAR";
                var times = Numbers((int) sampler["input"]!, 1);
                if (times.Length == 0) continue;
                if (!clip.Tracks.TryGetValue(part, out var track)) clip.Tracks[part] = track = new GlbModel.Track();
                var path = (string?) channel["target"]!["path"];
                if (path is not ("translation" or "rotation" or "scale")) continue;
                var each = path == "rotation" ? 4 : 3;
                var numbers = Numbers((int) sampler["output"]!, each);
                // A curve has the slope into and out of each key round its value; between keys as close as Blender makes them a line will do
                var (every, skip) = kind == "CUBICSPLINE" ? (3 * each, each) : (each, 0);
                if (numbers.Length != times.Length * every) throw new InvalidDataException($"The file is damaged: the animation {clip.Name}");
                float[] Key(int i) => numbers[(i * every + skip)..(i * every + skip + each)];
                var steps = kind == "STEP";
                if (path == "rotation")
                    track.Rotations = new GlbModel.Keys<Quaternion>(times, times.Select((_, i) => Key(i)).Select(key => Mirrored(Quaternion.Normalize(new Quaternion(key[0], key[1], key[2], key[3])))).ToArray(), steps);
                else
                {
                    var keys = times.Select((_, i) => Key(i)).Select(key => new Vector3(key[0], key[1], key[2]));
                    if (path == "scale") track.Scales = new GlbModel.Keys<Vector3>(times, keys.ToArray(), steps);
                    else track.Positions = new GlbModel.Keys<Vector3>(times, keys.Select(Mirrored).ToArray(), steps);
                }

                clip.Seconds = Math.Max(clip.Seconds, times[^1]);
            }

            if (clip.Tracks.Count > 0) model.Clips[clip.Name] = clip;
        }
    }
}
