using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using CustomBossChallenge.Visuals.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>A boss's own body: reading a .glb file, and playing its animations</summary>
public class GlbTests
{
    /// <summary>Puts a small .glb file together</summary>
    private sealed class Glb
    {
        private readonly List<byte> binary = [];
        internal readonly JObject Json = JObject.Parse("""
            {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [], "meshes": [], "materials": [],
             "accessors": [], "bufferViews": [], "animations": [], "buffers": [{}]}
            """);

        internal JArray List(string name) => (JArray) Json[name]!;

        internal int Add(string list, string json)
        {
            List(list).Add(JObject.Parse(json));
            return List(list).Count - 1;
        }

        private int Accessor(byte[] bytes, int count, string type, int kind)
        {
            while (binary.Count % 4 != 0) binary.Add(0);
            var view = Add("bufferViews", $$"""{"buffer": 0, "byteOffset": {{binary.Count}}, "byteLength": {{bytes.Length}}}""");
            binary.AddRange(bytes);
            return Add("accessors", $$"""{"bufferView": {{view}}, "count": {{count}}, "type": "{{type}}", "componentType": {{kind}}}""");
        }

        internal int Floats(string type, int each, params float[] numbers) => Accessor(numbers.SelectMany(BitConverter.GetBytes).ToArray(), numbers.Length / each, type, 5126);

        internal int Shorts(params ushort[] numbers) => Accessor(numbers.SelectMany(BitConverter.GetBytes).ToArray(), numbers.Length, "SCALAR", 5123);

        /// <summary>A triangle in the plane of x and y that faces the front</summary>
        internal int Triangle(string more = "")
        {
            var positions = Floats("VEC3", 3, 0, 0, 0, 1, 0, 0, 0, 2, 0);
            return Add("meshes", $$"""{"primitives": [{"attributes": {"POSITION": {{positions}}}, "indices": {{Shorts(0, 1, 2)}}{{more}}}]}""");
        }

        internal byte[] File()
        {
            Json["buffers"]![0]!["byteLength"] = binary.Count;
            var text = Encoding.UTF8.GetBytes(Json.ToString()).ToList();
            while (text.Count % 4 != 0) text.Add(32);
            while (binary.Count % 4 != 0) binary.Add(0);
            using var file = new MemoryStream();
            using var writer = new BinaryWriter(file);
            writer.Write(0x46546C67);
            writer.Write(2);
            writer.Write(12 + 8 + text.Count + 8 + binary.Count);
            writer.Write(text.Count);
            writer.Write(0x4E4F534A);
            writer.Write(text.ToArray());
            writer.Write(binary.Count);
            writer.Write(0x004E4942);
            writer.Write(binary.ToArray());
            return file.ToArray();
        }

        internal GlbModel Read() => GlbFile.Read(File());
    }

    private static Glb Simple()
    {
        var glb = new Glb();
        glb.Add("nodes", $$"""{"name": "Body", "mesh": {{glb.Triangle()}}, "translation": [1, 2, 3], "children": [1]}""");
        glb.Add("nodes", $$"""{"name": "Wing", "mesh": 0, "rotation": [0, 0.70710677, 0, 0.70710677], "scale": [2, 2, 2]}""");
        return glb;
    }

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"{actual}, expected {expected}");

    [Fact]
    public void Parts_hang_on_each_other_and_are_mirrored_to_unitys_axes()
    {
        var model = Simple().Read();
        Assert.Equal(["Body", "Wing"], model.Parts.Select(part => part.Name));
        Assert.Equal([-1, 0], model.Parts.Select(part => part.Parent));
        Near(new Vector3(-1, 2, 3), model.Parts[0].Rest.Position);
        // The corner at x = 1 is turned a quarter round y, made twice as big and moved with the body: (1, 0, 0) is (1, 2, 1) in glTF
        Near(new Vector3(-1, 2, 1), Vector3.Transform(model.Parts[1].Pieces[0].Positions[1], model.AtRest()[1]));
        Assert.Equal((0, 1), (model.IndexOf("body"), model.IndexOf("Wing")));
        Assert.Equal(-1, model.IndexOf("Tail"));
    }

    [Fact]
    public void Triangles_still_face_the_front()
    {
        var piece = Simple().Read().Parts[0].Pieces[0];
        Assert.Equal([0, 2, 1], piece.Triangles);
        // Without normals in the file they are worked out: glTF's front is +z, which stays
        Assert.All(piece.Normals, normal => Near(Vector3.UnitZ, normal));
    }

    [Fact]
    public void The_box_is_round_all_that_is_seen_at_rest()
    {
        var glb = Simple();
        glb.List("nodes")[0]["children"] = new JArray(1, 2);
        glb.Add("nodes", """{"name": "Hidden", "mesh": 0, "translation": [100, 0, 0], "scale": [0, 0, 0]}""");
        var (low, high) = glb.Read().Box();
        Near(new Vector3(-2, 2, 1), low);
        Near(new Vector3(-1, 6, 3), high);
    }

    [Fact]
    public void Colours_are_as_the_eye_sees_them()
    {
        var glb = new Glb();
        glb.Add("nodes", $$"""{"mesh": {{glb.Triangle(""", "material": 1""")}}}""");
        glb.Add("materials", """{"name": "Plain", "pbrMetallicRoughness": {"baseColorFactor": [1, 0.21404114, 0, 1]}}""");
        glb.Add("materials", """{"name": "Glass", "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorFactor": [0, 0, 0, 0.25]}}""");
        glb.Add("materials", """{"name": "Eye", "emissiveFactor": [0, 1, 0], "extensions": {"KHR_materials_emissive_strength": {"emissiveStrength": 5}}}""");
        var model = glb.Read();
        Near(new Vector3(1, 0.5f, 0), model.Materials[0].Color);
        Assert.Equal((false, false, -1), (model.Materials[0].SeeThrough, model.Materials[0].Glows, model.Materials[0].Image));
        Assert.Equal((true, 0.25f), (model.Materials[1].SeeThrough, model.Materials[1].Alpha));
        Assert.True(model.Materials[2].Glows);
        Near(Vector3.UnitY, model.Materials[2].Color);
        Assert.Equal(1, model.Parts[0].Pieces[0].Material);
    }

    private static Glb Moving(string interpolation = "LINEAR")
    {
        var glb = Simple();
        var times = glb.Floats("SCALAR", 1, 0, 1, 2);
        var numbers = interpolation == "CUBICSPLINE"
            ? glb.Floats("VEC3", 3, 9, 9, 9, 0, 0, 0, 9, 9, 9, 9, 9, 9, 0, 4, 0, 9, 9, 9, 9, 9, 9, 0, 8, 0, 9, 9, 9)
            : glb.Floats("VEC3", 3, 0, 0, 0, 0, 4, 0, 0, 8, 0);
        glb.Add("animations", $$"""
            {"name": "Idle", "samplers": [{"input": {{times}}, "output": {{numbers}}, "interpolation": "{{interpolation}}"}],
             "channels": [{"sampler": 0, "target": {"node": 1, "path": "translation"} }]}
            """);
        glb.Add("animations", $$"""
            {"name": "Hit", "samplers": [{"input": {{glb.Floats("SCALAR", 1, 0, 0.5f)}}, "output": {{glb.Floats("VEC3", 3, 1, 1, 1, 3, 3, 3)}}}],
             "channels": [{"sampler": 0, "target": {"node": 0, "path": "scale"} }]}
            """);
        return glb;
    }

    [Theory]
    [InlineData("LINEAR", 2)]
    [InlineData("CUBICSPLINE", 2)]
    [InlineData("STEP", 0)]
    public void An_animation_goes_from_key_to_key(string interpolation, float halfway)
    {
        var clip = Moving(interpolation).Read().Clips["idle"];
        Assert.Equal(2, clip.Seconds);
        Assert.Equal(halfway, clip.Tracks[1].At(0.5f, GlbModel.Pose.None).Position.Y);
        Assert.Equal(4, clip.Tracks[1].At(1, GlbModel.Pose.None).Position.Y);
        Assert.Equal(8, clip.Tracks[1].At(9, GlbModel.Pose.None).Position.Y);
        Assert.Equal(new Vector3(7), clip.Tracks[1].At(1, GlbModel.Pose.None with {Scale = new Vector3(7)}).Scale);
    }

    [Fact]
    public void A_loop_goes_round_and_one_plays_over_it()
    {
        var player = new GlbPlayer(Moving().Read(), "Idle");
        player.Advance(1);
        Assert.Equal(4, player.Poses[1].Position.Y);
        player.Advance(1.5f);
        Assert.Equal(2, player.Poses[1].Position.Y);

        Assert.True(player.Play("Hit"));
        Assert.False(player.Play("Dance"));
        Assert.Equal(("Idle", "Hit"), (player.Looping, player.Playing));
        // Softly over from where it was
        player.Advance(GlbPlayer.BlendSeconds / 2);
        Assert.InRange(player.Poses[0].Scale.X, 1.01f, 1.2f);
        player.Advance(0.25f);
        // The wing, which Hit says nothing about, goes on
        Assert.InRange(player.Poses[1].Position.Y, 3.2f, 3.4f);
        player.Advance(0.5f);
        Assert.Null(player.Playing);
        player.Advance(1);
        Assert.Equal(1, player.Poses[0].Scale.X);
    }

    [Fact]
    public void Nothing_comes_after_the_end()
    {
        var player = new GlbPlayer(Moving().Read(), "Idle");
        Assert.True(player.Play("Hit", hold: true));
        Assert.False(player.Ended);
        player.Advance(2);
        Assert.True(player.Ended);
        Assert.False(player.Play("Hit"));
        Assert.Equal(3, player.Poses[0].Scale.X);
    }

    [Fact]
    public void Another_loop_or_none()
    {
        var player = new GlbPlayer(Moving().Read(), "Nothing");
        Assert.Null(player.Looping);
        player.Advance(1);
        Assert.Equal(0, player.Poses[1].Position.Y);
        Assert.True(player.Loop("Idle"));
        Assert.False(player.Loop("Nothing"));
        player.Advance(1);
        Assert.Equal(4, player.Poses[1].Position.Y);
        Assert.True(player.Loop(null));
        player.Advance(1);
        Assert.Equal(0, player.Poses[1].Position.Y);
    }

    private static void Refused(Action<Glb> change, string because)
    {
        var glb = Simple();
        change(glb);
        Assert.Contains(because, Assert.Throws<InvalidDataException>(() => glb.Read()).Message);
    }

    [Fact]
    public void What_cant_be_shown_is_refused_with_what_to_do()
    {
        Refused(glb => glb.Json["skins"] = new JArray(new JObject()), "skeleton");
        Refused(glb => glb.Json["extensionsRequired"] = new JArray("KHR_draco_mesh_compression"), "KHR_draco_mesh_compression");
        Refused(glb => glb.List("meshes")[0]["primitives"]![0]!["targets"] = new JArray(new JObject()), "shape keys");
        Refused(glb => glb.List("buffers")[0]["uri"] = "body.bin", "glTF Binary");
        Refused(glb => glb.Json["scenes"] = new JArray(new JObject()), "nothing to show");
        Refused(glb => glb.List("accessors")[0]["sparse"] = new JObject(), "sparse");
        Assert.Contains(".glb", Assert.Throws<InvalidDataException>(() => GlbFile.Read(Encoding.UTF8.GetBytes("{\"asset\": {\"version\": \"2.0\"}}"))).Message);
    }

    [Fact]
    public void A_damaged_file_is_refused()
    {
        Refused(glb => glb.List("nodes")[1]["children"] = new JArray(0), "two others");
        Refused(glb => glb.List("nodes")[0]["mesh"] = 7, "damaged");
        Refused(glb => glb.List("bufferViews")[0]["byteLength"] = 1 << 20, "damaged");
        Refused(glb => glb.List("accessors")[1]["count"] = 2, "triangles");
        var file = Simple().File();
        Assert.Contains("cut off", Assert.Throws<InvalidDataException>(() => GlbFile.Read(file[..^20])).Message);
        // However it is damaged, it is only refused
        for (var i = 12; i < file.Length; i += 7)
        {
            var broken = (byte[]) file.Clone();
            broken[i] ^= 0x15;
            try
            {
                GlbFile.Read(broken);
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    [Fact]
    public void Three_bands_of_light()
    {
        var color = new Vector3(0.5f, 0.4f, 0.3f);
        var (shade, plain, light) = (ToonShade.ColorAt(color, false, 0.1f), ToonShade.ColorAt(color, false, 0.6f), ToonShade.ColorAt(color, false, 0.95f));
        Assert.Equal(color, plain);
        Assert.True(shade.X < color.X && light.X > color.X);
        Assert.Equal(color, ToonShade.ColorAt(color, true, 0.1f));
        Assert.Equal((1f, 0.5f, 0f), (ToonShade.Lit(Vector3.UnitY, Vector3.UnitY), ToonShade.Lit(Vector3.UnitX, Vector3.UnitY), ToonShade.Lit(-Vector3.UnitY, Vector3.UnitY)));
    }

    [Fact]
    public void The_light_stays_where_it_is_when_the_boss_turns()
    {
        var facing = ToonShade.ToLight(0, 12);
        Assert.True(facing is {Y: > 0.5f, Z: > 0.2f, X: > 0.2f});
        // A quarter round with the clock: what was its front is now to one side, and its left side to the viewer
        var turned = ToonShade.ToLight(3, 12);
        Near(new Vector3(-facing.Z, facing.Y, facing.X), turned);
        Assert.Equal([0, 1, 11, 6, 6, 0], new[] {0f, 40, -30, 180, -180, 359}.Select(degrees => ToonShade.StepOf(degrees, 12)));
    }

    [Fact]
    public void The_line_holds_together_at_a_hard_edge()
    {
        Vector3[] positions = [Vector3.Zero, Vector3.Zero, Vector3.One], normals = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        var outwards = ToonShade.Outwards(positions, normals);
        Assert.Equal(outwards[0], outwards[1]);
        Near(Vector3.Normalize(new Vector3(1, 1, 0)), outwards[0]);
        Assert.Equal(Vector3.UnitZ, outwards[2]);
    }
}
