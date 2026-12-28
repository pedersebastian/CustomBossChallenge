using System;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// A colour that comes in from the edges of the screen for a while (<see cref="BossContext.GlowScreen"/>): behind the buttons and the
/// numbers, and never a flash, as it takes a moment to come and to go. One at a time: the last a boss asked for.
/// </summary>
internal static class ScreenGlow
{
    internal const string GlowName = "CustomBossGlow";
    private const float FadeSeconds = 0.35f, Most = 0.75f;
    private const int Size = 64;

    private static GameObject? shown;
    private static Image? image;
    private static Sprite? edges;
    private static BossType owner;
    private static IntPtr body;
    private static Color color;
    private static long end = -1;
    private static float strength;

    /// <summary>What is on the screen, for tests</summary>
    internal static (GameObject Object, Color Color)? Now => shown != null && shown.activeInHierarchy ? (shown, image!.color) : null;

    internal static bool Show(BossType boss, Bloon? onMap, Color with, float seconds, long frame)
    {
        if (!(seconds > 0) || !(with.a > 0)) return false;
        (owner, body, color) = (boss, onMap?.Pointer ?? IntPtr.Zero, with);
        end = float.IsPositiveInfinity(seconds) ? long.MaxValue : frame + Math.Max(1, BossTimer.Frames(seconds));
        return true;
    }

    /// <summary>It fades away now</summary>
    internal static bool End(BossType boss)
    {
        if (end < 0 || owner != boss) return false;
        end = -1;
        return true;
    }

    /// <summary>Every simulation frame: its time may be up, or the boss that made it gone</summary>
    internal static void Step(Bloon? boss, long frame)
    {
        if (end < 0) return;
        var there = boss is {IsDestroyed: false} && boss.health > 0 ? boss.Pointer : IntPtr.Zero;
        if (frame >= end || body != IntPtr.Zero && body != there) end = -1;
    }

    internal static void Clear()
    {
        (end, strength) = (-1, 0);
        if (shown != null) Object.Destroy(shown);
        (shown, image) = (null, null);
    }

    /// <summary>Called every frame the game draws</summary>
    internal static void Update()
    {
        var on = end >= 0;
        if (!on && strength <= 0)
        {
            if (shown != null && shown.activeSelf) shown.SetActive(false);
            return;
        }

        if (InGame.instance?.bridge?.Simulation is null)
        {
            Clear();
            return;
        }

        // The time of the screen and not of the match, so it isn't torn at three times the speed
        strength = Mathf.Clamp01(strength + (on ? 1 : -1) * Time.unscaledDeltaTime / FadeSeconds);
        if (shown == null && !Build()) return;
        if (!shown!.activeSelf)
        {
            shown.SetActive(true);
            Fit();
        }

        var now = new Color(color.r, color.g, color.b, Math.Min(color.a, Most) * Mathf.SmoothStep(0, 1, strength));
        if (image!.color != now) image.color = now;
    }

    private static bool Build()
    {
        var ui = Object.FindObjectOfType<BossUI>();
        if (ui == null) return false;
        var canvas = ui.GetComponentInParent<Canvas>().rootCanvas.transform;
        shown = new GameObject(GlowName) {layer = canvas.gameObject.layer};
        var rect = shown.AddComponent<RectTransform>();
        rect.SetParent(canvas, false);
        // Behind everything else, so nothing the player reads or clicks is under it
        rect.SetAsFirstSibling();
        (rect.anchorMin, rect.anchorMax) = (Vector2.zero, Vector2.one);
        image = shown.AddComponent<Image>();
        image.sprite = Edges();
        image.raycastTarget = false;
        shown.SetActive(false);
        return true;
    }

    /// <summary>The part of the screen with the map: the towers to buy are beside it, and would hide that edge</summary>
    private static void Fit()
    {
        var rect = shown!.GetComponent<RectTransform>();
        (rect.offsetMin, rect.offsetMax) = (Vector2.zero, Vector2.zero);
        var map = InGame.instance.mapRect;
        if (map == null) return;
        // Bottom left and top right, by way of the screen: the two are on canvases of their own
        var corners = new Il2CppStructArray<Vector3>(4);
        map.GetWorldCorners(corners);
        var canvas = rect.parent.Cast<RectTransform>();
        if (!On(canvas, map, corners[0], out var from) || !On(canvas, map, corners[2], out var to)) return;
        var whole = canvas.rect;
        from = Vector2.Max(from, whole.min);
        to = Vector2.Min(to, whole.max);
        if (to.x - from.x < whole.width / 2 || to.y - from.y < whole.height / 2) return;
        (rect.offsetMin, rect.offsetMax) = (from - whole.min, to - whole.max);
    }

    private static bool On(RectTransform canvas, RectTransform part, Vector3 corner, out Vector2 at) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, RectTransformUtility.WorldToScreenPoint(CameraOf(part), corner),
            CameraOf(canvas), out at);

    private static Camera? CameraOf(Component part)
    {
        var canvas = part.GetComponentInParent<Canvas>().rootCanvas;
        return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    /// <summary>White that is clear in the middle and full at the edges, one for the session</summary>
    private static Sprite Edges()
    {
        if (edges != null) return edges;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {name = GlowName, hideFlags = HideFlags.DontUnloadUnusedAsset, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear};
        for (var y = 0; y < Size; y++)
        for (var x = 0; x < Size; x++)
        {
            var (across, up) = ((x + 0.5f) / Size * 2 - 1, (y + 0.5f) / Size * 2 - 1);
            var out4 = Mathf.Pow(Mathf.Pow(Math.Abs(across), 4) + Mathf.Pow(Math.Abs(up), 4), 0.25f);
            texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.62f, 1.05f, out4))));
        }

        texture.Apply();
        edges = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
        edges.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return edges;
    }
}
