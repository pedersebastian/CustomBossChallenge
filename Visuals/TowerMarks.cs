using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// The marks a boss puts on towers (<see cref="BossContext.MarkTower"/>), so it is seen which ones it holds and for how long: an icon over
/// the tower with a ring round it that runs out, and the tower's outline and paint in the same colour. The simulation's time counts, as for
/// <see cref="BossMapRings"/>.
/// </summary>
internal static class TowerMarks
{
    internal const string MarkName = "CustomBossTowerMark";

    /// <summary>How many one boss may show at a time</summary>
    internal const int Most = 100;

    /// <summary>How high over the tower the icon is, and how wide it and its ring are, on the scale of the towers' reach</summary>
    private const float Height = 34, IconSize = 12, RingRadius = 9.5f, RingWidth = 1.8f;

    private const float Nearer = 300;

    /// <summary>Over the pictures some towers are made of, such as the temples</summary>
    private const int Order = 5000;

    private const int Segments = 48;

    /// <summary>How much of the colour the tower itself gets</summary>
    private const float Paint = 0.45f;

    private static readonly int Outline = Shader.PropertyToID("_OutlineColor");
    private static readonly int[] Colours = [Shader.PropertyToID("_Color"), Shader.PropertyToID("_BaseColor")];

    private sealed class Mark
    {
        public required BossType Owner;
        public required Tower Tower;

        /// <summary>The boss that was on the map when it was put on, which it goes with, or zero</summary>
        public IntPtr Body;

        public string Icon = "";
        public long Start, End;
        public Color Color;

        public GameObject? Object;
        public SpriteRenderer? Picture;
        public Mesh? Ring;
        public int Left = -1;
        public readonly List<Object> Made = [];

        /// <summary>The tower's display that is painted: an upgrade gives it another</summary>
        public IntPtr Painted;
        public readonly List<(Renderer Renderer, MaterialPropertyBlock? Before)> Parts = [];
    }

    private static readonly List<Mark> Marks = [];
    private static Material? template;

    /// <summary>Loads the icons: the game can only do that into a picture of the interface</summary>
    private static readonly Dictionary<string, Image> Icons = new();

    internal static IEnumerable<(BossType Owner, Tower Tower, GameObject? Object, float Share)> Shown(long frame) =>
        Marks.Select(mark => (mark.Owner, mark.Tower, mark.Object, ShareOf(mark, frame)));

    /// <summary>Finds the shader while the main menu has it, and keeps it</summary>
    internal static void Prepare()
    {
        if (template != null || Shader.Find("Sprites/Default") is not { } shader) return;
        // Over the map, the towers and the bloons
        template = new Material(shader) {name = MarkName, hideFlags = HideFlags.DontUnloadUnusedAsset, renderQueue = 3500};
    }

    internal static bool Put(BossType owner, Bloon? body, Tower? tower, string icon, float seconds, long frame, Color color)
    {
        if (tower is not {IsDestroyed: false} || !(seconds > 0)) return false;
        // One for each tower, whoever put it there: two would each put back what the other had painted
        var mark = Marks.Find(one => one.Tower.Pointer == tower.Pointer);
        if (mark == null)
        {
            if (Marks.Count(one => one.Owner == owner) >= Most) return false;
            Marks.Add(mark = new Mark {Owner = owner, Tower = tower});
        }

        // The same again only gets another time, as a boss may do every frame
        if (mark.Icon != icon || mark.Color != color) TakeOff(mark);
        mark.Owner = owner;
        (mark.Body, mark.Icon, mark.Color, mark.Start) = (body?.Pointer ?? IntPtr.Zero, icon, color, frame);
        mark.End = float.IsPositiveInfinity(seconds) ? long.MaxValue : frame + Math.Max(1, BossTimer.Frames(seconds));
        return true;
    }

    internal static bool Remove(BossType owner, Tower? tower) => tower != null && Remove(mark => mark.Owner == owner && mark.Tower.Pointer == tower.Pointer) > 0;

    internal static int RemoveAll(BossType owner) => Remove(mark => mark.Owner == owner);

    internal static void Clear() => Remove(_ => true);

    /// <summary>Every simulation frame: those whose time is up go, and those of a tower or a boss that is gone</summary>
    internal static void Step(Bloon? boss, long frame)
    {
        if (Marks.Count == 0) return;
        var body = boss is {IsDestroyed: false} && boss.health > 0 ? boss.Pointer : IntPtr.Zero;
        Remove(mark => frame >= mark.End || frame < mark.Start || mark.Body != IntPtr.Zero && mark.Body != body || mark.Tower.IsDestroyed);
    }

    private static int Remove(Predicate<Mark> which)
    {
        var gone = Marks.FindAll(which);
        if (gone.Count == 0) return 0;
        Marks.RemoveAll(which);
        foreach (var mark in gone) TakeOff(mark);
        return gone.Count;
    }

    private static void TakeOff(Mark mark)
    {
        Unpaint(mark);
        foreach (var made in mark.Made)
        {
            if (made != null) Object.Destroy(made);
        }

        mark.Made.Clear();
        (mark.Object, mark.Picture, mark.Ring, mark.Left) = (null, null, null, -1);
    }

    /// <summary>Called every frame the game draws</summary>
    internal static void Update()
    {
        if (Marks.Count == 0 || template == null) return;
        if (InGame.instance?.bridge?.Simulation is not { } sim || BossPresentation.MapRoot() is not { } map || Camera.main is not { } camera) return;
        var frame = (long) sim.time.elapsed;
        foreach (var mark in Marks)
        {
            if (mark.Tower.IsDestroyed || mark.Tower.GetUnityDisplayNode() is not { } display || display == null) continue;
            if (mark.Painted != display.gameObject.Pointer) Dress(mark, display.gameObject);
            if (mark.Object == null) Build(mark, map);
            var place = mark.Object!.transform;
            // Nearer to the camera, which sees no depth: also over the boss when it passes
            place.position = display.transform.position + Vector3.up * Height - camera.transform.forward * Nearer;
            place.rotation = camera.transform.rotation;
            if (mark.Picture!.sprite == null && IconOf(mark.Icon) is { } sprite)
            {
                mark.Picture.sprite = sprite;
                var size = sprite.bounds.size;
                mark.Picture.transform.localScale = Vector3.one * (IconSize / Mathf.Max(0.001f, size.x, size.y));
            }

            RunOut(mark, 1 - ShareOf(mark, frame));
        }
    }

    /// <summary>How much of its time is gone</summary>
    private static float ShareOf(Mark mark, long frame) =>
        mark.End == long.MaxValue ? 0 : Mathf.Clamp01((frame - mark.Start) / (float) (mark.End - mark.Start));

    private static Sprite? IconOf(string icon)
    {
        if (icon.Length == 0) return null;
        if (!Icons.TryGetValue(icon, out var picture) || picture == null)
        {
            var loader = new GameObject("CustomBossTowerMarkIcon");
            loader.SetActive(false);
            Object.DontDestroyOnLoad(loader);
            Icons[icon] = picture = loader.AddComponent<Image>();
            picture.SetSprite(icon);
        }

        return picture.sprite is { } sprite && sprite != null ? sprite : null;
    }

    private static void Build(Mark mark, Transform map)
    {
        var root = new GameObject(MarkName) {layer = map.gameObject.layer};
        root.transform.SetParent(map, false);
        root.transform.localScale = Vector3.one / Mathf.Max(0.0001f, map.lossyScale.x);
        mark.Object = root;
        mark.Made.Add(root);

        var picture = new GameObject("Icon") {layer = root.layer};
        picture.transform.SetParent(root.transform, false);
        mark.Picture = picture.AddComponent<SpriteRenderer>();
        mark.Picture.sharedMaterial = template;
        mark.Picture.sortingOrder = Order + 2;

        // Dark under the colour, so what is gone of the time is seen too
        Ring(mark, "Behind", new Color(0.05f, 0.05f, 0.08f, 0.65f), 0.7f);
        mark.Ring = Ring(mark, "Time", mark.Color with {a = 1}, 0);
    }

    private static Mesh Ring(Mark mark, string name, Color color, float wider)
    {
        var part = new GameObject(name) {layer = mark.Object!.layer};
        part.transform.SetParent(mark.Object.transform, false);
        // The camera looks along +z: a little behind the icon, and the dark one behind the other
        part.transform.localPosition = new Vector3(0, 0, wider > 0 ? 0.2f : 0.1f);
        var points = new Vector3[(Segments + 1) * 2];
        var white = new Color[points.Length];
        for (var i = 0; i <= Segments; i++)
        {
            // From the top, the way a clock goes, so it is the last part that goes first
            var angle = i * Mathf.PI * 2 / Segments;
            var way = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0);
            points[i * 2] = way * (RingRadius - RingWidth / 2 - wider);
            points[i * 2 + 1] = way * (RingRadius + RingWidth / 2 + wider);
            white[i * 2] = white[i * 2 + 1] = Color.white;
        }

        var mesh = new Mesh {name = MarkName, vertices = points, colors = white, triangles = Corners(Segments)};
        mesh.RecalculateBounds();
        var material = new Material(template!) {color = color};
        mark.Made.Add(mesh);
        mark.Made.Add(material);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = Order + (wider > 0 ? 0 : 1);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return mesh;
    }

    private static int[] Corners(int segments)
    {
        var corners = new int[segments * 6];
        for (var i = 0; i < segments; i++)
        {
            var (at, to) = (i * 6, i * 2);
            (corners[at], corners[at + 1], corners[at + 2]) = (to, to + 1, to + 3);
            (corners[at + 3], corners[at + 4], corners[at + 5]) = (to, to + 3, to + 2);
        }

        return corners;
    }

    private static void RunOut(Mark mark, float left)
    {
        var segments = Mathf.CeilToInt(left * Segments);
        if (segments == mark.Left || mark.Ring == null) return;
        mark.Left = segments;
        mark.Ring.triangles = Corners(segments);
    }

    /// <summary>The tower's outline in the colour, and some of it in its paint. Its materials, which others share, stay as they are.</summary>
    private static void Dress(Mark mark, GameObject display)
    {
        var renderers = display.GetComponentsInChildren<Renderer>();
        // The game builds a new display over a few frames
        if (renderers.Length == 0) return;
        Unpaint(mark);
        mark.Painted = display.Pointer;
        var paint = Color.Lerp(Color.white, mark.Color, Paint) with {a = 1};
        foreach (var renderer in renderers)
        {
            var material = renderer.sharedMaterial;
            if (material == null || !material.HasProperty(Outline)) continue;
            MaterialPropertyBlock? before = null;
            var block = new MaterialPropertyBlock();
            if (renderer.HasPropertyBlock())
            {
                renderer.GetPropertyBlock(before = new MaterialPropertyBlock());
                renderer.GetPropertyBlock(block);
            }

            block.SetColor(Outline, mark.Color with {a = 1});
            foreach (var id in Colours)
            {
                if (material.HasProperty(id)) block.SetColor(id, material.GetColor(id) * paint);
            }

            renderer.SetPropertyBlock(block);
            mark.Parts.Add((renderer, before));
        }
    }

    private static void Unpaint(Mark mark)
    {
        foreach (var (renderer, before) in mark.Parts)
        {
            if (renderer != null) renderer.SetPropertyBlock(before);
        }

        mark.Parts.Clear();
        mark.Painted = IntPtr.Zero;
    }
}
