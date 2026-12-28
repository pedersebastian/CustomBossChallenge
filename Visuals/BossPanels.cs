using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.TowerSelectionMenu;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// Shows what mod bosses say with <see cref="BossPanel"/> and <see cref="BossShieldBar"/>: a panel for each boss that has one on,
/// under each other below the left end of the boss's health bar, a line about the selected tower under them, and the bar of a
/// boss's shield under the skulls. Built once a match, the first time each is needed, and gone with it.
/// </summary>
internal static class BossPanels
{
    internal const string PanelName = "CustomBossPanel", TowerLineName = "CustomBossTowerLine", ShieldName = "CustomBossShield";

    private static readonly Color GaugeBack = new(0.05f, 0.08f, 0.2f, 0.85f), Unlit = new(0.12f, 0.14f, 0.25f, 0.75f);

    /// <summary>A boss's panel on the screen, and what it shows, so only what has changed is set</summary>
    private sealed class Shown
    {
        public GameObject Object = null!;
        public RectTransform Rect = null!;
        public Image Icon = null!, Fill = null!, Back = null!, Mark = null!;
        public TMP_Text Text = null!;
        public readonly List<Image> Pips = [];
        public string? IconIs, TextIs, PipIconIs;
        public (bool Icon, bool Gauge, int Pips) Laid = (false, false, -1);
        public float Height;
    }

    private static readonly Dictionary<BossPanel, Shown> Panels = [];
    private static BossUI? ui;
    private static RectTransform? canvas;
    private static TMP_Text? towerLine;
    private static string towerShown = "";
    private static GameObject? shield;
    private static Image? shieldFill, shieldTexture, shieldIcon;
    private static string? shieldIconIs;
    private static Vector2 shieldAt;
    private static GameObject?[] gameBars = [];
    private static bool noShieldBar;

    /// <summary>For tests: the panel of a boss on the screen, the line about the tower, and the shield's bar</summary>
    internal static GameObject? PanelOf(Il2CppAssets.Scripts.Data.Boss.BossType boss) =>
        Array.Find(BossHooks.Looks, look => look.Boss == boss) is { } look && Panels.TryGetValue(look.Panel, out var shown) &&
        shown.Object != null && shown.Object.activeInHierarchy ? shown.Object : null;

    internal static string? TowerLine => towerLine != null && towerLine.gameObject.activeInHierarchy ? towerShown : null;
    internal static float? ShieldShown => shield != null && shield.activeInHierarchy && shieldFill != null ? shieldFill.fillAmount : null;
    internal static GameObject? ShieldBar => shield != null && shield.activeInHierarchy ? shield : null;

    /// <summary>
    /// What mod bosses have under the health bar now, for what CBC puts there itself: the bars, also one a mod made itself as a copy of
    /// the tail's bar, and the panels and the line about the tower when asked for
    /// </summary>
    internal static IEnumerable<RectTransform> Under(BossUI ui, bool panels)
    {
        if (ui.tailBar != null && ui.tailBarImg != null)
        {
            var (tail, path) = (ui.tailBar.transform, PathOf(ui.tailBarImg.transform, ui.tailBar.transform));
            for (var i = 0; i < tail.parent.childCount; i++)
            {
                var bar = tail.parent.GetChild(i);
                if (bar != tail && bar.gameObject.activeInHierarchy && bar.Find(path) != null) yield return bar.Cast<RectTransform>();
            }
        }

        if (!panels) yield break;
        foreach (var shown in Panels.Values)
        {
            if (shown.Object != null && shown.Object.activeInHierarchy) yield return shown.Rect;
        }

        if (towerLine != null && towerLine.gameObject.activeInHierarchy) yield return towerLine.rectTransform;
    }

    /// <summary>Called every frame</summary>
    internal static void Update()
    {
        var looks = BossHooks.Looks;
        var playing = looks.Length > 0 && InGame.instance?.bridge?.Simulation is {GameOver: false};
        if (!playing)
        {
            Clear();
            return;
        }

        UpdateShield();
        var line = looks.Any(look => look.Panel.TowerText != null) && TowerSelectionMenu.instance?.selectedTower?.tower is { } tower
            ? looks.Select(look => Ask(look, tower)).FirstOrDefault(text => !string.IsNullOrEmpty(text))
            : null;
        if (Panels.Count == 0 && line == null && !looks.Any(look => look.Panel.Visible)) return;
        if (!FindScreen()) return;

        var corner = Corner();
        foreach (var look in looks)
        {
            var panel = look.Panel;
            if (!Panels.TryGetValue(panel, out var shown) || shown.Object == null)
            {
                if (!panel.Visible) continue;
                Panels[panel] = shown = Build();
                PaceHud.PlaceSoon();
            }

            if (shown.Object.activeSelf != panel.Visible)
            {
                shown.Object.SetActive(panel.Visible);
                PaceHud.PlaceSoon();
            }

            if (!panel.Visible) continue;
            Fill(shown, panel);
            var at = new Vector3(corner.x + shown.Rect.rect.width / 2, corner.y - shown.Rect.rect.height / 2);
            if (shown.Rect.localPosition != at) shown.Rect.localPosition = at;
            corner.y -= shown.Rect.rect.height * 1.12f;
        }

        ShowTower(line, corner);
    }

    /// <summary>The match is over: the objects go with it, or are taken away here when the match only starts again</summary>
    internal static void Clear()
    {
        if (Panels.Count == 0 && towerLine == null && shield == null && ui == null) return;
        foreach (var shown in Panels.Values)
        {
            if (shown.Object != null) Object.Destroy(shown.Object);
        }

        if (towerLine != null) Object.Destroy(towerLine.gameObject);
        if (shield != null) Object.Destroy(shield);
        Panels.Clear();
        (ui, canvas, towerLine, shield, shieldFill, shieldTexture, shieldIcon, shieldIconIs) = (null, null, null, null, null, null, null, null);
        towerShown = "";
    }

    private static readonly HashSet<string> Told = [];

    private static string? Ask(BossHooks.Look look, Il2CppAssets.Scripts.Simulation.Towers.Tower tower)
    {
        try
        {
            return look.Context is {Manager: not null} context ? look.Panel.TowerText?.Invoke(context, tower) : null;
        }
        catch (Exception e)
        {
            HookTrace.Failed(look.Name, nameof(BossPanel.TowerText), e);
            if (Told.Add(look.Name)) BTD_Mod_Helper.ModHelper.Warning<CustomBossChallenge>($"The boss {look.Name} failed in its panel's TowerText: {e}");
            return null;
        }
    }

    private static bool FindScreen()
    {
        if (ui != null && canvas != null) return true;
        ui = Object.FindObjectOfType<BossUI>();
        if (ui == null || ui.hpBarImg == null) return false;
        canvas = ui.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();
        // Another match's screen: the last one went with its match
        noShieldBar = false;
        return true;
    }

    /// <summary>
    /// Where the first panel's top left corner goes: under the health bar's row of skulls, or the bar of the shield. They follow the
    /// boss panel, which slides in, and which the game puts at different heights on narrow and wide screens. The left end is clear of the
    /// shop, the round and the settings button on every screen format, and of the tower menu on either side.
    /// </summary>
    private static Vector3 Corner()
    {
        var corner = LowerLeft(ui!.hpBarImg.rectTransform);
        if (ShieldSpot() is { } bar) corner.y = LowerLeft(bar).y;
        var height = canvas!.rect.height;
        // Between two bosses the health bar is above the screen, and "Tier 2/5 appears in..." is where it was: under that then
        return new Vector3(corner.x - height * 0.031f, Math.Min(corner.y - height * 0.018f, canvas.rect.yMax - height * 0.1f), 0);
    }

    private static Vector3 LowerLeft(RectTransform bar) => canvas!.InverseTransformPoint(bar.TransformPoint(new Vector3(bar.rect.xMin, bar.rect.yMin)));

    // ---- The panel

    private static Shown Build()
    {
        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var height = canvas!.rect.height * 0.052f;
        var middle = new Vector2(0.5f, 0.5f);
        var made = ModHelperPanel.Create(new Info(PanelName, 0, 0, height * 6, height) {Anchor = middle, Pivot = middle}, VanillaSprites.MainBGPanelBlue);
        made.transform.SetParent(canvas, false);
        // Right after the boss panel, so the tower menus and popups cover it like they cover that
        SetAfter(made.transform);
        var group = made.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var shown = new Shown {Object = made.gameObject, Rect = made.GetComponent<RectTransform>(), Height = height};
        shown.Icon = Picture(made.transform, "Icon");
        var text = made.AddText(new Info("Text", 0, 0, height, height * 0.5f), "", height * 0.42f, TextAlignmentOptions.MidlineLeft);
        OneLine(text.Text, height * 0.42f);
        shown.Text = text.Text;
        shown.Back = Bar(made.transform, "GaugeBack", GaugeBack);
        shown.Fill = Bar(made.transform, "Gauge", Color.white);
        shown.Fill.type = Image.Type.Filled;
        shown.Fill.fillMethod = Image.FillMethod.Horizontal;
        shown.Mark = Bar(made.transform, "Mark", Color.white);
        return shown;
    }

    private static void SetAfter(Transform added)
    {
        var above = ui!.transform;
        while (above.parent != null && above.parent != canvas!.transform) above = above.parent;
        if (above.parent == canvas!.transform) added.SetSiblingIndex(above.GetSiblingIndex() + 1);
    }

    private static void Fill(Shown shown, BossPanel panel)
    {
        var pips = panel.PipIcon == null ? 0 : Math.Clamp(panel.MostPips, 0, 10);
        var wanted = (Icon: panel.Icon != null, Gauge: panel.Gauge != null, pips);
        if (shown.Laid != wanted) Lay(shown, wanted);

        if (panel.Icon != null && shown.IconIs != panel.Icon) shown.Icon.SetSprite(shown.IconIs = panel.Icon);
        if (shown.TextIs != panel.Text) EditorRows.SetText(shown.Text, CbcText.Shape(shown.TextIs = panel.Text ?? ""));
        if (shown.Text.color != panel.TextColor) shown.Text.color = panel.TextColor;

        if (panel.Gauge is { } gauge)
        {
            gauge = float.IsNaN(gauge) ? 0 : Mathf.Clamp01(gauge);
            if (shown.Fill.fillAmount != gauge) shown.Fill.fillAmount = gauge;
            if (shown.Fill.color != panel.GaugeColor) shown.Fill.color = panel.GaugeColor;
        }

        var marked = panel is {Gauge: not null, GaugeMark: >= 0 and <= 1};
        if (shown.Mark.gameObject.activeSelf != marked) shown.Mark.gameObject.SetActive(marked);
        if (marked)
        {
            var back = shown.Back.rectTransform;
            var at = back.anchoredPosition + new Vector2(back.sizeDelta.x * (panel.GaugeMark!.Value - 0.5f), 0);
            if (shown.Mark.rectTransform.anchoredPosition != at) shown.Mark.rectTransform.anchoredPosition = at;
        }

        for (var i = 0; i < pips; i++)
        {
            var pip = shown.Pips[i];
            if (shown.PipIconIs != panel.PipIcon) pip.SetSprite(panel.PipIcon!);
            var color = i < panel.Pips ? Color.white : Unlit;
            if (pip.color != color) pip.color = color;
        }

        if (pips > 0) shown.PipIconIs = panel.PipIcon;
    }

    /// <summary>Puts the parts in their places: the text gets the room that the icon and the pips leave, and the gauge is under it</summary>
    private static void Lay(Shown shown, (bool Icon, bool Gauge, int Pips) with)
    {
        shown.Laid = with;
        var (height, width) = (shown.Height, shown.Rect.rect.width);
        shown.Icon.gameObject.SetActive(with.Icon);
        Put(shown.Icon.rectTransform, -width / 2 + height * 0.55f, 0, height * 0.82f, height * 0.82f);

        var left = -width / 2 + height * (with.Icon ? 1.1f : 0.3f);
        var right = width / 2 - height * 0.28f;
        var y = with.Gauge ? height * 0.17f : 0;
        var size = height * (with.Gauge ? 0.42f : 0.56f);
        var step = Math.Min(size * 0.95f, (right - left) * 0.6f / Math.Max(1, with.Pips));
        while (shown.Pips.Count < with.Pips)
        {
            shown.Pips.Add(Picture(shown.Object.transform, "Pip" + shown.Pips.Count));
            shown.PipIconIs = null;
        }

        for (var i = 0; i < shown.Pips.Count; i++)
        {
            shown.Pips[i].gameObject.SetActive(i < with.Pips);
            Put(shown.Pips[i].rectTransform, right - step * (with.Pips - i - 0.5f), y, Math.Min(size, step * 1.05f), Math.Min(size, step * 1.05f));
        }

        var end = right - step * with.Pips - (with.Pips > 0 ? height * 0.12f : 0);
        Put(shown.Text.rectTransform, (left + end) / 2, y, end - left, height * (with.Gauge ? 0.5f : 0.7f));
        shown.Text.fontSizeMax = height * (with.Gauge ? 0.42f : 0.5f);
        foreach (var part in new[] {shown.Back, shown.Fill})
        {
            part.gameObject.SetActive(with.Gauge);
            Put(part.rectTransform, (left + right) / 2, -height * 0.23f, right - left, height * 0.2f);
        }

        Put(shown.Mark.rectTransform, 0, -height * 0.23f, height * 0.05f, height * 0.34f);
    }

    // ---- The line about the selected tower

    private static void ShowTower(string? text, Vector3 corner)
    {
        if (text == null)
        {
            if (towerLine == null || !towerLine.gameObject.activeSelf) return;
            towerLine.gameObject.SetActive(false);
            PaceHud.PlaceSoon();
            return;
        }

        if (towerLine == null) towerLine = BuildLine();
        // Also the first time: a text that has just been made is on
        if (!towerLine.gameObject.activeSelf || towerShown == "")
        {
            towerLine.gameObject.SetActive(true);
            PaceHud.PlaceSoon();
        }

        if (text != towerShown) EditorRows.SetText(towerLine, CbcText.Shape(towerShown = text));
        var rect = towerLine.rectTransform;
        var at = new Vector3(corner.x + rect.rect.width / 2, corner.y - rect.rect.height / 2);
        if (rect.localPosition != at) rect.localPosition = at;
    }

    private static TMP_Text BuildLine()
    {
        using var leftovers = new ModHelperLeftovers();
        var height = canvas!.rect.height * 0.04f;
        var middle = new Vector2(0.5f, 0.5f);
        var line = ModHelperText.Create(new Info(TowerLineName, 0, 0, canvas.rect.height * 0.6f, height) {Anchor = middle, Pivot = middle}, "",
            height * 0.68f, TextAlignmentOptions.MidlineLeft);
        line.transform.SetParent(canvas, false);
        SetAfter(line.transform);
        OneLine(line.Text, height * 0.68f);
        towerShown = "";
        return line.Text;
    }

    // ---- The shield's bar

    private static RectTransform? ShieldSpot() => shield != null && shield.activeInHierarchy ? shield.GetComponent<RectTransform>() : null;

    private static void UpdateShield()
    {
        var boss = BossHooks.OnMap is { } there ? InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.CurrentBoss : null;
        var left = BossBody.Shield(boss);
        var look = left > 0 ? BossHooks.Looks.FirstOrDefault(look => look.Boss == BossHooks.OnMap!.Value.Boss)?.Shield : null;
        var up = look is {Visible: true};
        if (up && shield == null && FindScreen() && !noShieldBar)
        {
            BuildShield();
            PaceHud.PlaceSoon();
        }

        if (shield == null) return;
        if (shield.activeSelf != up)
        {
            shield.SetActive(up);
            PaceHud.PlaceSoon();
        }

        if (!up) return;

        var share = Mathf.Clamp01(left / Math.Max(1, BossBody.MaxShield(boss)));
        if (shieldFill!.fillAmount != share) shieldFill.fillAmount = share;
        var ends = BossBody.ShieldSecondsLeft(boss, (long) InGame.instance.bridge.Simulation.time.elapsed) < look!.BlinkSeconds;
        var color = ends && Mathf.Repeat(Time.unscaledTime * 4, 1) < 0.5f ? Color.Lerp(look.Color, Color.white, 0.7f) : look.Color;
        if (shieldTexture!.color != color) shieldTexture.color = color;
        if (shieldIcon != null && shieldIconIs != (look.Icon ?? ""))
        {
            shieldIconIs = look.Icon ?? "";
            shieldIcon.gameObject.SetActive(look.Icon != null);
            if (look.Icon != null) shieldIcon.SetSprite(look.Icon);
        }

        // Under the game's own bars there (Diamondback's tail, Blastapopoulos's heat, Dreadbloon's armour) when the match has one too
        var rect = shield.GetComponent<RectTransform>();
        var at = shieldAt - new Vector2(0, gameBars.Count(bar => bar != null && bar.activeInHierarchy) * rect.rect.height * 1.6f);
        if (rect.anchoredPosition != at) rect.anchoredPosition = at;
    }

    /// <summary>
    /// A copy of the game's bar for Diamondback's tail, under the skulls: its own look and place, with one colour in it and no
    /// animator, so the game leaves it alone
    /// </summary>
    private static void BuildShield()
    {
        noShieldBar = true;
        if (ui!.tailBar == null || ui.tailBarImg == null) return;
        var tail = ui.tailBar.transform;
        var copy = Object.Instantiate(ui.tailBar, tail.parent, false);
        copy.name = ShieldName;
        copy.transform.SetSiblingIndex(tail.GetSiblingIndex() + 1);
        foreach (var animator in copy.GetComponentsInChildren<Animator>(true)) Object.Destroy(animator);
        foreach (var name in new[] {"RedFlash", "Highlight", "FortifiedOFF"}) Child(copy, name)?.gameObject.SetActive(false);
        shieldIcon = Child(copy, "FortifiedON")?.GetComponent<Image>();
        shieldFill = copy.transform.Find(PathOf(ui.tailBarImg.transform, tail))?.GetComponent<Image>();
        shieldTexture = Child(copy, "Texture")?.GetComponent<Image>();
        if (shieldFill == null || shieldTexture == null)
        {
            Object.Destroy(copy);
            return;
        }

        if (Child(copy, "BG")?.GetComponent<Image>() is { } behind) behind.color = GaugeBack;
        shieldTexture.sprite = Plain();
        shieldAt = copy.GetComponent<RectTransform>().anchoredPosition;
        gameBars = [ui.tailBar, ui.heatBar, ui.armourBarContainer];
        shieldIconIs = null;
        shield = copy;
    }

    // ---- Parts

    private static Transform? Child(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name);

    private static string PathOf(Transform part, Transform root)
    {
        var path = part.name;
        for (var at = part.parent; at != null && at != root; at = at.parent) path = at.name + "/" + path;
        return path;
    }

    private static Image Picture(Transform parent, string name)
    {
        var image = Bar(parent, name, Color.white);
        image.sprite = null;
        image.preserveAspect = true;
        return image;
    }

    private static Image Bar(Transform parent, string name, Color color)
    {
        var made = new GameObject(name);
        var rect = made.AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        var image = made.AddComponent<Image>();
        image.sprite = Plain();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Put(RectTransform rect, float x, float y, float width, float height)
    {
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private static Sprite? plain;

    /// <summary>A white picture to colour, one for the session</summary>
    private static Sprite Plain()
    {
        if (plain != null) return plain;
        var texture = Texture2D.whiteTexture;
        plain = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        plain.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return plain;
    }

    /// <summary>On one line, smaller when it is too long: the languages differ</summary>
    private static void OneLine(TMP_Text text, float size)
    {
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSizeMax = size;
        text.fontSizeMin = size * 0.4f;
        text.enableAutoSizing = true;
        text.raycastTarget = false;
    }
}
