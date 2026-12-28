using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.Display;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// Gives a boss made from a host colours of its own (<see cref="Api.ModCustomBoss.BodyColours"/>): the textures of the body are copied
/// and painted, and the game's materials of that boss (<see cref="IsOf"/>) draw the copies. It is the materials themselves that are
/// changed and not what each part of the body has, as the game keeps putting its own back when the boss is hurt, comes or goes. They
/// get their textures back when another boss from the same host arrives and when the match ends, so what falls apart after a boss is in its colours too.
/// </summary>
internal static class BodyPainter
{
    /// <summary>How often the materials are looked at again, in seconds: the game has others for a damaged boss</summary>
    private const float CheckInterval = 0.25f;

    /// <summary>The widest a painted texture gets. The boss is a few hundred pixels on the screen</summary>
    private const int MostPixels = 1024;

    private static readonly string[] TextureNames = {"_MainTex", "_MeshTexture", "_BaseMap"};

    /// <summary>The game's materials that are painted now</summary>
    private static readonly List<(BossType Host, Material Material)> Changed = new();
    private static readonly Dictionary<(IntPtr Texture, byte[] Ramp), Texture2D> Textures = new();

    /// <summary>The game's own texture of each painted one</summary>
    private static readonly Dictionary<IntPtr, Texture> Unpainted = new();
    private static readonly HashSet<string> Failed = new();

    /// <summary>The colours each host's materials have now. Two bosses made from the same one share them: the last to come decides.</summary>
    private static readonly Dictionary<BossType, byte[]> Now = new();
    private static readonly List<Seen> Bosses = new();
    private static float nextCheck;

    /// <summary>The frame the last texture was made in</summary>
    private static int madeIn;

    /// <summary>A boss on the map in colours of its own</summary>
    private sealed class Seen
    {
        public Bloon Bloon = null!;
        public string Id = "";
        public BossType Host;
        public byte[] Ramp = null!;
        public IntPtr Body;
    }

    /// <summary>How many of the game's materials are painted now, for tests</summary>
    internal static int Count => Changed.Count;

    /// <summary>What is kept for the match, for tests: nothing once it is left</summary>
    internal static int Held => Textures.Count;

    /// <summary>Called twice a frame: before the look of the tier is put on, and last, so the host is never seen</summary>
    internal static void Update()
    {
        if (!BodyColours.Any && Held == 0) return;
        if (!CustomBossState.IsActive || InGame.instance?.bridge?.Simulation == null)
        {
            Clear();
            if (!CustomBossState.IsActive && Held > 0) Release();
            return;
        }

        var due = Time.unscaledTime >= nextCheck;
        if (due) nextCheck = Time.unscaledTime + CheckInterval;
        for (var i = Bosses.Count - 1; i >= 0; i--)
        {
            if (Bosses[i].Bloon.IsDestroyed) Bosses.RemoveAt(i);
        }

        if (InGame.instance.bridge.Simulation.map?.spawner?.bossBloonManager?.CurrentBoss is {IsDestroyed: false} current) Meet(current, due);
        foreach (var boss in Bosses)
        {
            var graphic = boss.Bloon.GetUnityDisplayNode();
            var body = graphic != null ? graphic.Pointer : IntPtr.Zero;
            if (!due && body == boss.Body) continue;
            boss.Body = body;
            // Not done: goes on in the next frame
            if (graphic != null && Now.TryGetValue(boss.Host, out var ramp) && ramp == boss.Ramp && !Paint(graphic, boss)) boss.Body = IntPtr.Zero;
        }
    }

    /// <summary>The boss that came last: its host's materials get its colours, or their own back when it has none</summary>
    private static void Meet(Bloon bloon, bool due)
    {
        var seen = Bosses.Find(boss => boss.Bloon.Pointer == bloon.Pointer);
        if (seen != null && !due) return;
        var id = bloon.bloonModel.id;
        // The game uses a boss's place in memory again for the next one
        if (seen != null && seen.Id == id) return;
        if (seen != null) Bosses.Remove(seen);
        var tier = TierMath.TierOf(id);
        if (tier <= 0 || CustomBossState.ActiveOptions is not { } options) return;
        var (shown, elite) = options.BossOf(tier);
        var host = BossList.IsModBoss(shown) ? BossList.Host(shown) : shown;
        // With a model of its own nothing of the host is seen
        var ramp = BodyModels.Of(shown, elite) == null ? BodyColours.Of(BossList.Name(shown), elite) : null;
        if (Now.TryGetValue(host, out var before) && before != ramp) Restore(host);
        if (ramp == null) return;
        Now[host] = ramp;
        Bosses.Add(new Seen {Bloon = bloon, Id = id, Host = host, Ramp = ramp});
    }

    /// <summary>
    /// Paints all that is seen, and of the rest no more than one texture a frame: a big one takes 30 ms, and the game has others for an
    /// Elite and a damaged boss that hang hidden on it. Returns whether all of it is painted.
    /// </summary>
    private static bool Paint(UnityDisplayNode body, Seen boss)
    {
        var done = true;
        foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
        {
            var hidden = !renderer.enabled || !renderer.gameObject.activeInHierarchy;
            foreach (var material in renderer.sharedMaterials)
            {
                if (hidden && madeIn == Time.frameCount)
                {
                    done = false;
                    continue;
                }

                if (material == null || !IsOf(material, boss.Host) || IsPainted(material)) continue;
                try
                {
                    SetTextures(material, texture => Painted(texture, boss.Ramp));
                    Changed.Add((boss.Host, material));
                }
                catch (Exception e)
                {
                    if (Failed.Add(material.name)) ModHelper.Warning<CustomBossChallenge>($"Couldn't paint {material.name} in the boss's colours: {e.Message}");
                }
            }
        }

        return done;
    }

    internal static bool IsPainted(Material material) => TextureNames.Any(name =>
        material.HasProperty(name) && material.GetTexture(name) is { } texture && texture != null && Unpainted.ContainsKey(texture.Pointer));

    /// <summary>
    /// Whether a material draws the body of this game boss, and not one of the many things that hang hidden on every bloon, such as a sticky
    /// bomb or a drone, or what CBC lays over tiers 6 to 10. The game names the bosses' own after them.
    /// </summary>
    internal static bool IsOf(Material material, BossType host) => material.shader != null && TierLookApplier.DrawsBody(material) &&
        !material.name.StartsWith("Tier") && (material.name.Contains(host.ToString()) || Nameless(host) is { } name && material.name.StartsWith(name));

    /// <summary>What belongs to a boss and isn't named after it: Bloonarius's drops, and Lych while it comes and goes</summary>
    private static string? Nameless(BossType host) => host switch
    {
        BossType.Bloonarius => "SludgeDrip",
        BossType.Lych => "Dissolve",
        _ => null
    };

    private static void SetTextures(Material material, Func<Texture, Texture?> change)
    {
        foreach (var name in TextureNames)
        {
            if (material.HasProperty(name) && material.GetTexture(name) is { } texture && texture != null && change(texture) is { } other) material.SetTexture(name, other);
        }
    }

    private static Texture2D Painted(Texture source, byte[] ramp)
    {
        if (Textures.TryGetValue((source.Pointer, ramp), out var painted) && painted != null) return painted;
        painted = Paint(source, new Rect(0, 0, source.width, source.height), ramp, true);
        madeIn = Time.frameCount;
        painted.name = source.name + " painted";
        Unpainted[painted.Pointer] = source;
        return Textures[(source.Pointer, ramp)] = painted;
    }

    /// <summary>A part of a texture in the colours, no bigger than it has to be</summary>
    internal static Texture2D Paint(Texture source, Rect part, byte[] ramp, bool mipmaps)
    {
        var shrink = Math.Max(1f, Math.Max(part.width, part.height) / MostPixels);
        var (width, height) = ((int) (part.width / shrink), (int) (part.height / shrink));
        // By way of the graphics card: the game's own textures can't be read from
        var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var before = RenderTexture.active;
        Texture2D painted;
        try
        {
            Graphics.Blit(source, target, new Vector2(part.width / source.width, part.height / source.height), new Vector2(part.x / source.width, part.y / source.height));
            RenderTexture.active = target;
            painted = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                wrapMode = source.wrapMode, filterMode = source.filterMode, anisoLevel = source.anisoLevel, hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            painted.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
        }

        // In the game's own memory: a copy into an array of C#'s goes pixel by pixel, a million times through the interop
        var pixels = painted.GetPixels32();
        foreach (ref var pixel in pixels.AsSpan())
        {
            var at = BodyColours.Lightness(pixel.r, pixel.g, pixel.b) * 3;
            pixel = new Color32(ramp[at], ramp[at + 1], ramp[at + 2], pixel.a);
        }

        painted.SetPixels32(pixels);
        // No copy in memory of its own: the graphics card has it now
        painted.Apply(mipmaps, true);
        return painted;
    }

    /// <summary>Gives a host's materials their own textures back</summary>
    private static void Restore(BossType host)
    {
        foreach (var (_, material) in Changed.Where(changed => changed.Host == host))
        {
            if (material != null) SetTextures(material, texture => Unpainted.GetValueOrDefault(texture.Pointer));
        }

        Changed.RemoveAll(changed => changed.Host == host);
        Now.Remove(host);
    }

    /// <summary>Gives the game its materials back: the match ends or starts again</summary>
    internal static void Clear()
    {
        foreach (var host in Now.Keys.ToArray()) Restore(host);
        Bosses.Clear();
    }

    private static void Release()
    {
        foreach (var texture in Textures.Values)
        {
            if (texture != null) Object.Destroy(texture);
        }

        Textures.Clear();
        Unpainted.Clear();
    }
}
