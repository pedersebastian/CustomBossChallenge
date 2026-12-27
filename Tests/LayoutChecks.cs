using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Where UI elements end up on the screen, to check that they don't overlap or stick out on any screen format
/// </summary>
internal static class LayoutChecks
{
    /// <summary>
    /// How far elements may overlap or stick out, in screen pixels, so rounding never fails a check
    /// </summary>
    public const float Tolerance = 1;

    private static readonly Il2CppStructArray<Vector3> Corners = new(4);

    /// <summary>
    /// The rectangle <paramref name="rect"/> covers on the screen, in pixels from the bottom left
    /// </summary>
    public static Rect ScreenRect(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        var canvas = rect.GetComponentInParent<Canvas>()?.rootCanvas;
        var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    public static Rect ScreenRect(Component component) => ScreenRect(component.GetComponent<RectTransform>());

    /// <summary>
    /// The rectangle a text's letters cover on the screen; its box is often much wider than what it shows
    /// </summary>
    public static Rect LettersRect(Il2CppTMPro.TMP_Text text)
    {
        text.ForceMeshUpdate();
        var bounds = text.textBounds;
        if (bounds.size.x <= 0) return Rect.zero;
        var canvas = text.GetComponentInParent<Canvas>()?.rootCanvas;
        var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var a = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(bounds.min));
        var b = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(bounds.max));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    /// <summary>
    /// Where the letters of <paramref name="text"/> are drawn on the screen. Unlike <see cref="LettersRect"/> it leaves
    /// out the room TextMesh Pro keeps around each glyph for the material's outline and shadow, which in some fonts,
    /// like the Japanese one, is much bigger than the outline that shows: lines that look well apart would count as
    /// running into each other.
    /// </summary>
    public static Rect InkRect(Il2CppTMPro.TMP_Text text)
    {
        text.ForceMeshUpdate();
        var info = text.textInfo;
        var padding = text.GetPaddingForMaterial();
        var (left, bottom, right, top) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (var i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];
            if (!character.isVisible) continue;
            var room = padding * character.scale;
            left = Mathf.Min(left, Mathf.Min(character.bottomLeft.x, character.topLeft.x) + room);
            right = Mathf.Max(right, Mathf.Max(character.topRight.x, character.bottomRight.x) - room);
            top = Mathf.Max(top, Mathf.Max(character.topLeft.y, character.topRight.y) - room);
            bottom = Mathf.Min(bottom, Mathf.Min(character.bottomLeft.y, character.bottomRight.y) + room);
        }

        if (left > right || bottom > top) return Rect.zero;
        var canvas = text.GetComponentInParent<Canvas>()?.rootCanvas;
        var camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var a = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(new Vector3(left, bottom)));
        var b = RectTransformUtility.WorldToScreenPoint(camera, text.transform.TransformPoint(new Vector3(right, top)));
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    public static Rect Screen => new(0, 0, UnityEngine.Screen.width, UnityEngine.Screen.height);

    public static bool Overlap(Rect a, Rect b) =>
        a.xMin < b.xMax - Tolerance && b.xMin < a.xMax - Tolerance &&
        a.yMin < b.yMax - Tolerance && b.yMin < a.yMax - Tolerance;

    public static bool Inside(Rect inner, Rect outer) =>
        inner.xMin >= outer.xMin - Tolerance && inner.xMax <= outer.xMax + Tolerance &&
        inner.yMin >= outer.yMin - Tolerance && inner.yMax <= outer.yMax + Tolerance;

    public static bool InsideHorizontally(Rect inner, Rect outer) =>
        inner.xMin >= outer.xMin - Tolerance && inner.xMax <= outer.xMax + Tolerance;

    public static string Describe(Rect rect) => $"x {rect.xMin:0}-{rect.xMax:0}, y {rect.yMin:0}-{rect.yMax:0}";

    /// <summary>
    /// What <paramref name="part"/> covers with all its images, such as a ribbon that reaches above its panel
    /// </summary>
    public static Rect DrawnRect(RectTransform part)
    {
        var all = ScreenRect(part);
        foreach (var image in part.GetComponentsInChildren<UnityEngine.UI.Image>())
        {
            if (!image.isActiveAndEnabled) continue;
            var rect = ScreenRect(image.rectTransform);
            all = Rect.MinMaxRect(Mathf.Min(all.xMin, rect.xMin), Mathf.Min(all.yMin, rect.yMin),
                Mathf.Max(all.xMax, rect.xMax), Mathf.Max(all.yMax, rect.yMax));
        }
        return all;
    }

    /// <summary>
    /// Every visible control on the screen that isn't part of <paramref name="ours"/>, on any screen space canvas, so
    /// buttons other mods add on their own canvases count too. Full screen click blockers are left out.
    /// </summary>
    public static IEnumerable<(string Name, Rect Rect)> OtherControls(params Transform[] ours)
    {
        foreach (var control in Object.FindObjectsOfType<UnityEngine.UI.Selectable>())
        {
            if (!control.isActiveAndEnabled || System.Array.Exists(ours, own => control.transform.IsChildOf(own))) continue;

            var canvas = control.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null || canvas.renderMode == RenderMode.WorldSpace) continue;

            var rect = ScreenRect(control);
            if (rect.width * rect.height > Screen.width * Screen.height / 4) continue;

            yield return ($"{canvas.name}/{control.name}", rect);
        }
    }
}
