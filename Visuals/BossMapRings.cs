using System;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// The rings a boss draws on the map to warn of an attack (<see cref="BossContext.ShowRing(float, float, float, float, Color)"/>):
/// the edge of the area, and a disc in it that grows and reaches the edge when the time is up. They follow the simulation's time, so
/// they stand still while the game is paused. Nothing is loaded for them, which would crash in a match: the meshes are made here.
/// </summary>
internal static class BossMapRings
{
    internal const string RingName = "CustomBossRing";

    /// <summary>How many one boss may show at a time: one that shows a new one every frame would fill the map</summary>
    internal const int Most = 64;

    private const int Segments = 72;
    private const float EdgeWidth = 1.6f;

    /// <summary>Over the ground and the game's track effects, under the towers and the bloons, which stand higher</summary>
    private const float Height = 0.6f;

    private sealed class Ring
    {
        public required BossType Owner;

        /// <summary>The boss that was on the map when it was shown, which it goes with, or zero</summary>
        public IntPtr Body;

        public Tower? Tower;
        public Bloon? Bloon;
        public float X, Y, Radius;
        public long Start, End;
        public Color Color;

        public GameObject? Object;
        public Transform? Disc;
        public readonly List<Object> Made = [];

        public bool IsOver(long frame, IntPtr body) =>
            frame >= End || frame < Start || Body != IntPtr.Zero && Body != body ||
            Tower is {IsDestroyed: true} || Bloon != null && (Bloon.IsDestroyed || Bloon.WasCollected);

        public (float X, float Y) Place =>
            Tower != null ? (Tower.Position.X, Tower.Position.Y) :
            Bloon != null ? (Bloon.Position.X, Bloon.Position.Y) : (X, Y);
    }

    private static readonly List<Ring> Rings = [];
    private static Material? template;

    /// <summary>The rings on the map: where, how wide and how much of the time is gone, for tests</summary>
    internal static IEnumerable<(BossType Owner, GameObject? Object, float X, float Y, float Radius, float Share)> Shown(long frame) =>
        Rings.Select(ring => (ring.Owner, ring.Object, ring.Place.X, ring.Place.Y, ring.Radius, ShareOf(ring, frame)));

    /// <summary>Finds the shader while the main menu has it, and keeps it</summary>
    internal static void Prepare()
    {
        if (template != null || Shader.Find("Sprites/Default") is not { } shader) return;
        template = new Material(shader)
            {name = "CustomBossRing", hideFlags = HideFlags.DontUnloadUnusedAsset, renderQueue = (int) RenderQueue.Transparent};
    }

    internal static bool Add(BossType owner, Bloon? body, Tower? tower, Bloon? bloon, float x, float y, float radius, float seconds, long frame, Color color)
    {
        if (!(radius > 0) || !float.IsFinite(radius) || !(seconds > 0) || !float.IsFinite(x) || !float.IsFinite(y)) return false;
        if (Rings.Count(ring => ring.Owner == owner) >= Most) return false;
        Rings.Add(new Ring
        {
            Owner = owner, Body = body?.Pointer ?? IntPtr.Zero, Tower = tower, Bloon = bloon, X = x, Y = y, Radius = radius, Start = frame,
            End = float.IsPositiveInfinity(seconds) ? long.MaxValue : frame + Math.Max(1, BossTimer.Frames(seconds)),
            Color = color
        });
        return true;
    }

    /// <summary>Every simulation frame: those whose time is up go, and those of a boss that is gone</summary>
    internal static void Step(Bloon? boss, long frame)
    {
        if (Rings.Count == 0) return;
        var body = boss is {IsDestroyed: false} && boss.health > 0 ? boss.Pointer : IntPtr.Zero;
        Remove(ring => ring.IsOver(frame, body));
    }

    internal static int Hide(BossType owner) => Remove(ring => ring.Owner == owner);

    internal static void Clear() => Remove(_ => true);

    private static int Remove(Predicate<Ring> which)
    {
        var gone = Rings.FindAll(which);
        if (gone.Count == 0) return 0;
        Rings.RemoveAll(which);
        foreach (var made in gone.SelectMany(ring => ring.Made))
        {
            if (made != null) Object.Destroy(made);
        }

        return gone.Count;
    }

    /// <summary>Called every frame the game draws</summary>
    internal static void Update()
    {
        if (Rings.Count == 0 || template == null) return;
        if (InGame.instance?.bridge?.Simulation is not { } sim || BossPresentation.MapRoot() is not { } map) return;
        var frame = (long) sim.time.elapsed;
        foreach (var ring in Rings)
        {
            if (ring.Tower is {IsDestroyed: true} || ring.Bloon is {IsDestroyed: true}) continue;
            if (ring.Object == null) Build(ring, map);
            var (x, y) = ring.Place;
            // The simulation's y goes down the screen, the map's z up
            ring.Object!.transform.position = new Vector3(x, Height, -y);
            ring.Disc!.localScale = Vector3.one * ShareOf(ring, frame);
        }
    }

    private static float ShareOf(Ring ring, long frame) =>
        ring.End == long.MaxValue ? 0 : Mathf.Clamp01((frame - ring.Start) / (float) (ring.End - ring.Start));

    private static void Build(Ring ring, Transform map)
    {
        var root = new GameObject(RingName) {layer = map.gameObject.layer};
        root.transform.SetParent(map, false);
        root.transform.rotation = Quaternion.identity;
        // The map's own size is the player's zoom: the ring is as wide as the towers reach
        root.transform.localScale = Vector3.one / Mathf.Max(0.0001f, map.lossyScale.x);
        ring.Object = root;
        ring.Made.Add(root);
        var inner = Mathf.Max(0, ring.Radius - EdgeWidth);
        Part(ring, "Edge", inner, 0.9f);
        ring.Disc = Part(ring, "Disc", 0, 0.3f);
        ring.Disc.localScale = Vector3.zero;
    }

    private static Transform Part(Ring ring, string name, float inner, float alpha)
    {
        var part = new GameObject(name) {layer = ring.Object!.layer};
        part.transform.SetParent(ring.Object.transform, false);
        var mesh = Band(inner, ring.Radius);
        var material = new Material(template!) {color = new Color(ring.Color.r, ring.Color.g, ring.Color.b, ring.Color.a * alpha)};
        ring.Made.Add(mesh);
        ring.Made.Add(material);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return part.transform;
    }

    /// <summary>A flat band round the middle, lying on the ground and seen from above; a disc when it begins in the middle</summary>
    private static Mesh Band(float inner, float outer)
    {
        var points = new Vector3[(Segments + 1) * 2];
        var white = new Color[points.Length];
        var corners = new int[Segments * 6];
        for (var i = 0; i <= Segments; i++)
        {
            var angle = i * Mathf.PI * 2 / Segments;
            var way = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
            points[i * 2] = way * inner;
            points[i * 2 + 1] = way * outer;
            white[i * 2] = white[i * 2 + 1] = Color.white;
            if (i == Segments) break;
            var (at, to) = (i * 6, i * 2);
            (corners[at], corners[at + 1], corners[at + 2]) = (to, to + 1, to + 3);
            (corners[at + 3], corners[at + 4], corners[at + 5]) = (to, to + 3, to + 2);
        }

        var mesh = new Mesh {name = RingName, vertices = points, colors = white, triangles = corners};
        mesh.RecalculateBounds();
        return mesh;
    }
}
