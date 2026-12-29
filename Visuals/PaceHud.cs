using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// Under the boss's health in custom games (#86): how fast the boss alive is losing health and how long the rest takes at
/// that pace. Folded away until the player opens it, and remembered between games like the boss line-up. It is only there
/// while a boss is alive, and not at all with <see cref="Settings.ShowBossDps"/> off.
/// </summary>
public static class PaceHud
{
    public const string PanelName = "CustomBossPace";
    private const float CheckInterval = 0.25f;
    private const string None = "-";

    private static MelonPreferences_Entry<bool>? showPace;

    private static MelonPreferences_Entry<bool> Preference => showPace ??=
        MelonPreferences.CreateCategory(nameof(CustomBossChallenge)).CreateEntry("ShowBossPace", false);

    public static bool Shown
    {
        get => Preference.Value;
        set => Preference.Value = value;
    }

    /// <summary>
    /// Tests only: the setting as if the player had chosen it, null for the player's setting
    /// </summary>
    internal static bool? ShowBossDpsOverride { get; set; }

    /// <summary>Whether the player wants the panel at all, open or folded: Show Boss DPS in Mod Settings</summary>
    public static bool Enabled => ShowBossDpsOverride ?? Settings.ShowBossDps;

    private static readonly BossPace Pace = new();

    /// <summary>What was measured of the boss alive</summary>
    public static (double? DamagePerSecond, TimeSpan? TimeLeft) Now => (Pace.DamagePerSecond, Pace.TimeLeft);

    private static ModHelperButton? panel;

    /// <summary>The panel in the game, or null; Unity's own null check, as it is destroyed with the match</summary>
    public static ModHelperButton? Panel => panel != null ? panel : null;

    private static ModHelperText? fold;
    private static readonly ModHelperText?[] Labels = new ModHelperText?[2];
    private static readonly ModHelperText?[] Values = new ModHelperText?[2];
    private static BossUI? bossUi;
    private static float nextCheck;
    private static bool? drawn;
    private static float lastBarHeight = float.NaN;

    /// <summary>What is above the panel has changed: it is placed in the next frame, and not up to a quarter of a second later</summary>
    internal static void PlaceSoon() => nextCheck = 0;

    /// <summary>
    /// Called every frame: looks at the boss's health, and every <see cref="CheckInterval"/> at the panel
    /// </summary>
    /// <param name="now">Look at the panel now</param>
    public static void Update(bool now = false)
    {
        var sim = Enabled && CustomBossState.IsActive ? InGame.instance?.bridge?.Simulation : null;
        var manager = sim?.map?.spawner?.bossBloonManager;
        var boss = manager?.CurrentBoss;
        if (sim == null || manager == null || boss?.bloonModel is not { } model || boss.health <= 0)
        {
            Pace.Clear();
            if (Panel != null) Object.Destroy(Panel.gameObject);
            panel = null;
            lastBarHeight = float.NaN;
            Stood.Clear();
            return;
        }

        Pace.Record(sim.time.elapsed, manager.CurrentBossTier, boss.health, model.maxHealth);
        if (!now && Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckInterval;

        if (bossUi == null) bossUi = Object.FindObjectOfType<BossUI>();
        if (bossUi == null || bossUi.hpBarImg == null || !bossUi.hpBarImg.isActiveAndEnabled) return;
        // The health bar slides in from above the screen when a boss comes: the panel comes once it stands still
        if (Panel == null && !BarStandsStill(bossUi)) return;
        if (Panel == null) Build(bossUi);
        if (drawn != Shown) Fold(Shown);
        Place(bossUi);
        if (!Shown) return;
        var (damage, left) = Now;
        Values[0]!.Text.text = damage is { } perSecond ? ShownNumber.Short(perSecond) : None;
        Values[1]!.Text.text = left is { } time ? RunStats.PlayTime(time.TotalSeconds) : None;
    }

    private static bool BarStandsStill(BossUI ui)
    {
        var height = ui.hpBarImg.transform.position.y;
        var still = Math.Abs(height - lastBarHeight) < 0.01f;
        lastBarHeight = height;
        return still;
    }

    private static RectTransform Canvas(Component near) =>
        near.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();

    private static void Build(BossUI ui)
    {
        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var canvas = Canvas(ui);
        var height = canvas.rect.height * 0.034f;
        panel = ModHelperButton.Create(new Info(PanelName, 0, 0, height * 3, height)
        {
            Anchor = new Vector2(0.5f, 0.5f), Pivot = new Vector2(1, 1)
        }, VanillaSprites.BlueInsertPanelRound, new Action(() =>
        {
            Shown = !Shown;
            nextCheck = 0;
        }));
        panel.transform.SetParent(canvas, false);
        fold = AddText("Fold", height, 0, 0, TextAlignmentOptions.Midline);
        // Left to right: the label and value of the damage, then of the time left, and the fold mark at the end
        Labels[0] = AddText("Label0", height, 0.3f, 4f, TextAlignmentOptions.MidlineLeft);
        Values[0] = AddText("Value0", height, 4.4f, 2.3f, TextAlignmentOptions.MidlineRight);
        Labels[1] = AddText("Label1", height, 7.3f, 4.2f, TextAlignmentOptions.MidlineLeft);
        Values[1] = AddText("Value1", height, 11.6f, 2.2f, TextAlignmentOptions.MidlineRight);
        EditorRows.SetText(Labels[0]!.Text, Texts.BossDps.T());
        EditorRows.SetText(Labels[1]!.Text, Texts.BossTimeLeft.T());
        foreach (var value in Values) EditorRows.SetText(value!.Text, None);
        drawn = null;
    }

    private static ModHelperText AddText(string name, float height, float x, float width, TextAlignmentOptions alignment)
    {
        var text = panel!.AddText(new Info(name, x * height, 0, width * height, height)
        {
            Anchor = new Vector2(0, 0.5f), Pivot = new Vector2(0, 0.5f)
        }, "", height * 0.62f, alignment);
        text.Text.enableAutoSizing = true;
        text.Text.fontSizeMin = height * 0.25f;
        text.Text.fontSizeMax = height * 0.62f;
        text.Text.textWrappingMode = TextWrappingModes.NoWrap;
        text.Text.raycastTarget = false;
        return text;
    }

    private static void Fold(bool shown)
    {
        drawn = shown;
        var height = panel!.RectTransform.sizeDelta.y;
        foreach (var text in Labels.Concat(Values)) text!.gameObject.SetActive(shown);
        panel.RectTransform.sizeDelta = new Vector2(height * (shown ? 15.1f : 5.4f), height);
        fold!.RectTransform.sizeDelta = new Vector2(height * (shown ? 1 : 5), height);
        fold.RectTransform.anchoredPosition = new Vector2(height * (shown ? 13.95f : 0.2f), 0);
        EditorRows.SetText(fold.Text, shown ? TierStrip.HigherMark : $"{Texts.BossDps.T()} {TierStrip.LowerMark}");
    }

    private static Il2CppStructArray<Vector3>? corners;

    /// <summary>
    /// At the right end of the health bar, under it and the bars some bosses have below it (a shield, Blastapopoulos's
    /// heat, Diamondback's tail, a mod boss's shield). Open it is as wide as the bar, so then it goes under a boss's own panels too.
    /// </summary>
    private static void Place(BossUI ui)
    {
        corners ??= new Il2CppStructArray<Vector3>(4);
        ui.hpBarImg.rectTransform.GetWorldCorners(corners);
        var right = corners[2].x;
        var bottom = corners[0].y;
        foreach (var bar in new[] {ui.armourBarContainer, ui.heatBar, ui.tailBar})
        {
            if (bar == null || !bar.activeInHierarchy) continue;
            foreach (var graphic in bar.GetComponentsInChildren<UnityEngine.UI.Graphic>())
            {
                if (!graphic.isActiveAndEnabled) continue;
                graphic.rectTransform.GetWorldCorners(corners);
                bottom = Math.Min(bottom, corners[0].y);
            }
        }

        foreach (var own in BossPanels.Under(ui, Shown))
        {
            own.GetWorldCorners(corners);
            bottom = Math.Min(bottom, corners[0].y);
        }

        var canvas = Canvas(ui);
        // The skulls on the bar reach a little below it
        var gap = canvas.rect.height * 0.016f * canvas.lossyScale.y;
        var top = bottom - gap;
        if (Shown) top = UnderOthers(canvas, right, top);
        panel!.transform.position = new Vector3(right, top, panel.transform.position.z);
    }

    /// <summary>Where each thing on the screen was when it was last looked at</summary>
    private static readonly Dictionary<IntPtr, Vector3> Stood = new();

    /// <summary>
    /// A boss mod may have put something of its own under the health bar, which CBC knows nothing of: the open line goes under that
    /// as well. It is what lies on the canvas itself, is small, and stands still: coins that fly by don't move the line, and neither do
    /// CBC's own messages, which are gone in a moment.
    /// </summary>
    private static float UnderOthers(RectTransform canvas, float right, float top)
    {
        var size = Vector2.Scale(panel!.RectTransform.sizeDelta, canvas.lossyScale);
        var most = Vector2.Scale(new Vector2(canvas.rect.width * 0.7f, canvas.rect.height * 0.15f), canvas.lossyScale);
        var others = new List<(Vector3 Low, Vector3 High)>();
        for (var i = 0; i < canvas.childCount; i++)
        {
            var child = canvas.GetChild(i);
            if (child.Pointer == panel.transform.Pointer || !child.gameObject.activeInHierarchy || child.TryCast<RectTransform>() is not { } rect) continue;
            if (child.name is BossHud.BannerName or Announcer.TextName) continue;
            rect.GetWorldCorners(corners);
            var (low, high) = (corners![0], corners[2]);
            // The box of a text is often much wider than what it says
            if (child.TryGetComponent<TMP_Text>(out var text))
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                var letters = text.textBounds;
                (low, high) = (child.TransformPoint(letters.min), child.TransformPoint(letters.max));
            }

            if (high.x - low.x > most.x || high.y - low.y > most.y || high.x - low.x <= 0 || high.y - low.y <= 0) continue;
            var still = Stood.TryGetValue(child.Pointer, out var before) && (before - low).sqrMagnitude < size.y * size.y * 1e-4f;
            Stood[child.Pointer] = low;
            // Beside the line, or further down than it would ever have to go
            if (!still || high.x <= right - size.x || low.x >= right || high.y < top - size.y * 5 || low.y >= top) continue;
            if (child.GetComponentsInChildren<UnityEngine.UI.Graphic>().Any(graphic => graphic.isActiveAndEnabled && graphic.color.a > 0)) others.Add((low, high));
        }

        foreach (var (low, high) in others.OrderByDescending(other => other.High.y))
        {
            if (high.y > top - size.y && low.y < top) top = low.y - size.y * 0.15f;
        }

        return top;
    }
}
