using BTD_Mod_Helper.Api.Components;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using Il2CppTMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// A boss's short messages on the screen (#446): one line at the top of the game, faded in and out, shaped for the
/// player's language so Arabic reads the right way. Bosses ask with <c>Announce</c> in their hook contexts.
/// </summary>
public static class Announcer
{
    public const string TextName = "CustomBossAnnouncement";

    private static readonly AnnounceQueue Queue = new();
    private static ModHelperText? line;
    private static CanvasGroup? group;
    private static string? shown;

    /// <summary>Seconds of play, in real time: it stops while the game is paused</summary>
    private static float clock;

    /// <summary>The game's top-level canvas of the match, found once</summary>
    private static RectTransform? canvas;

    /// <summary>Shows a text as it is written: it is shaped for Arabic when it is shown, so not one that <c>T()</c> shaped</summary>
    internal static void Show(string? text, float seconds) => Queue.Add(text, seconds);

    /// <summary>Called every frame: shows, fades and removes the line</summary>
    internal static void Update()
    {
        if (Queue.IsEmpty && line == null) return;

        // A clock that stands still while the game is paused (its time scale is 0), so a message isn't used up unseen (#478)
        if (Time.timeScale > 0) clock += FrameTime.Played(Time.unscaledDeltaTime);
        if (Queue.Current(clock) is not { } now || !CustomBossState.IsActive)
        {
            Remove();
            return;
        }

        if (line == null && !Build()) return;
        if (shown != now.Text)
        {
            shown = now.Text;
            EditorRows.SetText(line!.Text, CbcText.Shape(now.Text));
        }
        group!.alpha = now.Alpha;
    }

    /// <summary>The match is over: what was waiting is dropped and the line goes</summary>
    internal static void Clear()
    {
        Queue.Clear();
        Remove();
    }

    private static void Remove()
    {
        if (line != null) Object.Destroy(line.gameObject);
        line = null;
        group = null;
        shown = null;
    }

    private static bool Build()
    {
        if (canvas == null)
        {
            var rect = GameObject.Find("InGame/UIRect");
            canvas = rect != null ? rect.GetComponentInParent<Canvas>()?.rootCanvas.GetComponent<RectTransform>() : null;
            if (canvas == null) return false;
        }

        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var height = canvas.rect.height * 0.07f;
        line = ModHelperText.Create(new Info(TextName, 0, -canvas.rect.height * 0.14f, canvas.rect.width * 0.6f, height)
        {
            Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 1)
        }, "", height * 0.7f, TextAlignmentOptions.Center);
        line.transform.SetParent(canvas, false);
        line.Text.enableAutoSizing = true;
        line.Text.fontSizeMin = height * 0.35f;
        line.Text.fontSizeMax = height * 0.7f;
        line.Text.textWrappingMode = TextWrappingModes.NoWrap;
        line.Text.raycastTarget = false;
        group = line.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        shown = null;
        return true;
    }
}
