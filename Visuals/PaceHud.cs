using System;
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
/// while a boss is alive.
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

    /// <summary>
    /// Called every frame: looks at the boss's health, and every <see cref="CheckInterval"/> at the panel
    /// </summary>
    /// <param name="now">Look at the panel now</param>
    public static void Update(bool now = false)
    {
        var sim = CustomBossState.IsActive ? InGame.instance?.bridge?.Simulation : null;
        var manager = sim?.map?.spawner?.bossBloonManager;
        var boss = manager?.CurrentBoss;
        if (sim == null || manager == null || boss?.bloonModel is not { } model || boss.health <= 0)
        {
            Pace.Clear();
            if (Panel != null) Object.Destroy(Panel.gameObject);
            panel = null;
            lastBarHeight = float.NaN;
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
    /// heat, Diamondback's tail)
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

        var canvas = Canvas(ui);
        // The skulls on the bar reach a little below it
        var gap = canvas.rect.height * 0.016f * canvas.lossyScale.y;
        panel!.transform.position = new Vector3(right, bottom - gap, panel.transform.position.z);
    }
}
