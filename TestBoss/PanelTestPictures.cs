using System;
using System.Collections;
using System.IO;
using BTD_Mod_Helper.Api.Testing;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>Whether what a boss shows is on the screen, and pictures of it for someone to look at</summary>
internal static class PanelTestPictures
{
    /// <summary>Fails when a part of it is outside the screen</summary>
    public static void OnTheScreen(GameObject shown, ModTest test)
    {
        var corners = new Il2CppStructArray<Vector3>(4);
        shown.GetComponent<RectTransform>().GetWorldCorners(corners);
        var canvas = shown.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var (low, high) = (RectTransformUtility.WorldToScreenPoint(camera, corners[0]), RectTransformUtility.WorldToScreenPoint(camera, corners[2]));
        if (low.x < 0 || low.y < 0 || high.x > Screen.width || high.y > Screen.height || high.x <= low.x)
            throw new InvalidOperationException($"{shown.name} is from {low.ToString()} to {high.ToString()} on a screen of {Screen.width}x{Screen.height}, in {test.Name}");
    }

    /// <summary>Saves what is on the screen in the folder CBC_SCREENSHOTS says; does nothing without it</summary>
    public static IEnumerator Picture(string name)
    {
        if (Environment.GetEnvironmentVariable("CBC_SCREENSHOTS") is not {Length: > 0} folder) yield break;
        for (var i = 0; i < 5; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Directory.CreateDirectory(folder);
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), ImageConversion.EncodeToPNG(texture));
        UnityEngine.Object.Destroy(texture);
    }
}
