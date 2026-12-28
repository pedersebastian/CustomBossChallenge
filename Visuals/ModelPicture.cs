using System;
using CustomBossChallenge.Visuals.Models;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// Takes a picture of a boss's own model for its portrait and its icon, so it needn't have its host's when it has no pictures of its own.
/// Drawn straight to a texture: a camera of its own would have to wait for the game's, and could see what the game shows.
/// </summary>
internal static class ModelPicture
{
    private const int Pixels = 256;

    /// <summary>How much of the picture the model fills</summary>
    private const float Fills = 0.94f;

    /// <summary>From the front, a little from above and from the side, as the game's portraits are</summary>
    private static readonly Quaternion View = Quaternion.Euler(18, 180 + 24, 0);

    internal static Texture2D Take(BodyMeshes meshes)
    {
        var rest = meshes.Model.AtRest();
        var toView = Matrix4x4.Rotate(Quaternion.Inverse(View));
        var (low, high) = (Vector3.positiveInfinity, Vector3.negativeInfinity);
        var places = new Matrix4x4[rest.Length];
        for (var i = 0; i < rest.Length; i++)
        {
            places[i] = ToUnity(rest[i]);
            if (meshes.Parts[i] == null || Math.Abs(rest[i].GetDeterminant()) < 1e-9f) continue;
            foreach (var piece in meshes.Model.Parts[i].Pieces)
            {
                // What can be seen through, such as a shield, isn't in the picture: it would hide the boss
                if (IsSeeThrough(meshes.Model, piece)) continue;
                foreach (var position in piece.Positions)
                {
                    var at = toView.MultiplyPoint3x4(places[i].MultiplyPoint3x4(new Vector3(position.X, position.Y, position.Z)));
                    (low, high) = (Vector3.Min(low, at), Vector3.Max(high, at));
                }
            }
        }

        if (low.x > high.x) throw new InvalidOperationException("nothing of it can be seen at rest");
        var middle = (low + high) / 2;
        var half = Mathf.Max(high.x - low.x, high.y - low.y, 0.0001f) / 2 / Fills;
        var depth = high.z - low.z + half;
        // A camera looks along its own -z
        var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Translate(new Vector3(-middle.x, -middle.y, -middle.z + depth)) * toView;
        var target = RenderTexture.GetTemporary(Pixels, Pixels, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
        var before = RenderTexture.active;
        var draw = new CommandBuffer {name = "CustomBossPicture"};
        try
        {
            draw.SetRenderTarget(new RenderTargetIdentifier(target));
            draw.ClearRenderTarget(true, true, Color.clear);
            draw.SetViewProjectionMatrices(view, Matrix4x4.Ortho(-half, half, -half, half, 0.01f, depth * 2 + half));
            for (var i = 0; i < places.Length; i++)
            {
                if (meshes.Parts[i] is not { } part || Math.Abs(rest[i].GetDeterminant()) < 1e-9f) continue;
                for (var look = 0; look < part.Materials.Length; look++)
                {
                    if (part.Materials[look].renderQueue < (int) RenderQueue.Transparent) draw.DrawMesh(part.Mesh, places[i], part.Materials[look], look, 0);
                }
            }

            Graphics.ExecuteCommandBuffer(draw);
            RenderTexture.active = target;
            var picture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) {wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset};
            picture.ReadPixels(new Rect(0, 0, Pixels, Pixels), 0, 0, false);
            picture.Apply(false, false);
            return picture;
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            draw.Release();
        }
    }

    private static bool IsSeeThrough(GlbModel model, GlbModel.Piece piece) => piece.Material >= 0 && model.Materials[piece.Material].SeeThrough;

    /// <summary>System.Numerics multiplies a row from the left, Unity a column from the right</summary>
    private static Matrix4x4 ToUnity(Num.Matrix4x4 m) => new(new Vector4(m.M11, m.M12, m.M13, m.M14), new Vector4(m.M21, m.M22, m.M23, m.M24),
        new Vector4(m.M31, m.M32, m.M33, m.M34), new Vector4(m.M41, m.M42, m.M43, m.M44));
}
