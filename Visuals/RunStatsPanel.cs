using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppTMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// How the run went, at the left of the victory and defeat screens of custom games (#72): for every tier that arrived its
/// boss, its rounds, how long it was alive and the lives left when it was beaten, then the bosses beaten, the free retries
/// and the time played
/// </summary>
public static class RunStatsPanel
{
    public const string Name = "CustomBossRunStats";

    private const string None = "-";

    private const float Margin = 0.025f;
    private const float Width = 0.5f;
    private const float Line = 0.042f;

    // The parts from the top down, in lines
    private const float TitleHeight = 1.5f;
    private const float TitleAbove = 0.55f;
    private const float HeaderHeight = 0.85f;
    private const float RowHeight = 1.3f;
    private const float FooterHeight = 2.1f;
    private const float Bottom = 0.45f;

    /// <summary>The space inside the panel's frame, as a share of its width</summary>
    private const float Inset = 0.035f;

    /// <summary>From the middle of the screen to where the panel has to end: the card, and the box of the defeat screen</summary>
    private const float VictoryHalfWidth = 0.18f;
    private const float DefeatHalfWidth = 0.415f;

    private const float AboveBanner = 0.445f;

    private const float VictoryMaxHeight = 0.52f;
    /// <summary>What is left over the banner, with the ribbon above the panel</summary>
    private const float DefeatMaxHeight = 0.5f;

    /// <summary>Smaller than this there is no room for the word "Tier" in every language, only for its number</summary>
    private const float NumbersOnly = 0.6f;

    private static readonly Color Won = new(1f, 0.78f, 0.1f);
    private static readonly Color Lost = new(0.85f, 0.16f, 0.12f);
    private static readonly Color LostRow = new(1f, 0.42f, 0.38f);

    /// <summary>Where the columns are, as shares of a row's width: tier, rounds, time and lives</summary>
    private static readonly (float Center, float Width)[] Columns = {(0.225f, 0.17f), (0.425f, 0.23f), (0.66f, 0.24f), (0.89f, 0.19f)};

    /// <summary>The table: a header, a row per tier that arrived</summary>
    public static List<string[]> Table()
    {
        var times = RankedHud.TierTimes();
        var rows = new List<string[]> {new[] {"", Texts.StatsRounds.T(), Texts.RankedTime.T(), Texts.StatsLives.T()}};
        foreach (var run in CustomBossRun.Stats.Tiers)
        {
            var time = run.Tier <= times.Count ? times[run.Tier - 1] : null;
            rows.Add(new[]
            {
                Texts.TierTime.T(run.Tier), RunStats.RoundsUntil(run, Round), time is { } alive ? RankedTime.Format(alive) : None,
                run.Lives is { } lives ? ShownNumber.Grouped(lives) : None
            });
        }
        return rows;
    }

    /// <summary>The round the game ended on</summary>
    private static int Round => (InGame.instance?.bridge?.GetCurrentRound() ?? 0) + 1;

    /// <summary>Below the table: the whole run's</summary>
    public static List<(string Icon, string Label, string Value)> Footer()
    {
        var stats = CustomBossRun.Stats;
        var tiers = Math.Max(TierMath.ClampTiers(CustomBossState.ActiveOptions?.Tiers ?? 0), stats.Tiers.Count);
        return new()
        {
            (VanillaSprites.BossChallenge, Texts.StatsBeaten.T(), $"{stats.Tiers.Count(run => run.Beaten != null)}/{tiers}"),
            (VanillaSprites.RestartIcon, Texts.StatsRetries.T(), ShownNumber.Grouped(stats.Retries)),
            (VanillaSprites.StopWatch, Texts.StatsPlayTime.T(), RunStats.PlayTime(stats.Seconds))
        };
    }

    /// <summary>
    /// Puts the panel on <paramref name="screen"/>, made anew each time as every run has its own; the screens are reused, so
    /// outside a custom game an old one is taken away
    /// </summary>
    public static ModHelperPanel? Show(Component screen)
    {
        var old = screen.transform.Find(Name);
        if (old != null)
        {
            old.name = Name + "Old";
            old.gameObject.SetActive(false);
            Object.Destroy(old.gameObject);
        }
        if (!CustomBossState.IsActive || CustomBossState.ActiveOptions is not { } options) return null;

        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var canvas = screen.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>().rect;
        var table = Table();
        var tiers = CustomBossRun.Stats.Tiers;
        var lines = TitleHeight - TitleAbove + HeaderHeight + tiers.Count * RowHeight + FooterHeight + Bottom;
        // Smaller where it would reach the middle of a narrow screen, or with many tiers. All in shares of the height, which
        // the game's screens are sized by
        var defeat = screen.TryCast<BossDefeatScreen>() != null;
        var room = canvas.width / canvas.height / 2 - (defeat ? DefeatHalfWidth : VictoryHalfWidth) - Margin;
        var scale = Math.Clamp(Math.Min(room / Width, (defeat ? DefeatMaxHeight : VictoryMaxHeight) / (lines * Line)), 0.4f, 1);
        if (scale < NumbersOnly)
        {
            for (var i = 0; i < tiers.Count; i++) table[i + 1][0] = $"{tiers[i].Tier}";
        }
        var line = canvas.height * Line * scale;
        var width = canvas.height * Width * scale;
        // Above the banner of the defeat screen, which is wider than the rest of it; beside the card of the victory screen
        var panel = ModHelperPanel.Create(new Info(Name, canvas.height * Margin, 0, width, line * lines)
        {
            Anchor = new Vector2(0, defeat ? AboveBanner : 0.5f), Pivot = new Vector2(0, defeat ? 0 : 0.5f)
        }, VanillaSprites.MainBGPanelBlue);
        panel.transform.SetParent(screen.transform, false);
        panel.transform.SetAsLastSibling();
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // The ribbon stands a little above the panel's frame, as those of the game's screens do
        var ribbon = Part(panel, "Title", 0.5f, 0.86f, -TitleAbove, TitleHeight, line, VanillaSprites.RibbonWhite);
        ribbon.Background.color = defeat ? Lost : Won;
        Text(ribbon, "Text", Texts.StatsTitle.T(), 0.5f, 0.86f, 0.5f, line * 0.8f, TextAlignmentOptions.Midline, Color.white);

        var top = TitleHeight - TitleAbove;
        var header = Part(panel, "Header", 0.5f, 1 - 2 * Inset, top, HeaderHeight, line);
        for (var column = 1; column < Columns.Length; column++)
        {
            Text(header, $"Cell0_{column}", table[0][column], Columns[column].Center, Columns[column].Width, 0.5f, line * 0.52f,
                TextAlignmentOptions.Midline, BossHud.CurrentFrame);
        }
        top += HeaderHeight;

        for (var i = 0; i < tiers.Count; i++, top += RowHeight)
        {
            var beaten = tiers[i].Beaten != null;
            var row = Part(panel, $"Row{i + 1}", 0.5f, 1 - 2 * Inset, top, RowHeight - 0.08f, line, VanillaSprites.BlueInsertPanelRound);
            if (!beaten) row.Background.color = LostRow;
            var (boss, elite) = options.BossOf(tiers[i].Tier);
            var size = line * 1.12f;
            Icon(row, "Portrait", BossHud.HudIcon(boss, elite), 0.075f, 0.5f, size);
            Icon(row, "Result", beaten ? VanillaSprites.TickGreenIcon : VanillaSprites.CrossboneSkull, 0.115f, 0.28f, size * 0.55f);
            for (var column = 0; column < Columns.Length; column++)
            {
                Text(row, $"Cell{i + 1}_{column}", table[i + 1][column], Columns[column].Center, Columns[column].Width, 0.5f, line * 0.62f,
                    TextAlignmentOptions.Midline, column == 0 ? BossHud.CurrentFrame : Color.white);
            }
        }

        top += 0.1f;
        var footer = Footer();
        var share = (1 - 2 * Inset) / footer.Count;
        for (var i = 0; i < footer.Count; i++)
        {
            var (icon, label, value) = footer[i];
            var tile = Part(panel, $"Tile{i}", Inset + share * (i + 0.5f), share - 0.012f, top, FooterHeight - 0.1f, line,
                VanillaSprites.BlueInsertPanelRound);
            Text(tile, "Label", label, 0.5f, 0.95f, 0.74f, line * 0.5f, TextAlignmentOptions.Midline, BossHud.CurrentFrame);
            Icon(tile, "Icon", icon, 0.2f, 0.34f, line * 0.95f);
            Text(tile, "Value", value, 0.64f, 0.6f, 0.34f, line * 0.7f, TextAlignmentOptions.Midline, Color.white);
        }
        return panel;
    }

    /// <summary>A part of the panel across it, <paramref name="top"/> lines down</summary>
    private static ModHelperPanel Part(ModHelperPanel panel, string name, float center, float share, float top, float height, float line,
        string? sprite = null)
    {
        var width = panel.RectTransform.sizeDelta.x;
        return panel.AddPanel(new Info(name, center * width, -top * line, share * width, height * line)
        {
            Anchor = new Vector2(0, 1), Pivot = new Vector2(0.5f, 1)
        }, sprite);
    }

    private static ModHelperImage Icon(ModHelperPanel parent, string name, string sprite, float x, float y, float size)
    {
        var image = parent.AddImage(new Info(name, 0, 0, size, size) {Anchor = new Vector2(x, y), Pivot = new Vector2(0.5f, 0.5f)}, sprite);
        image.Image.preserveAspect = true;
        image.Image.raycastTarget = false;
        return image;
    }

    private static void Text(ModHelperPanel parent, string name, string value, float x, float share, float y, float size,
        TextAlignmentOptions alignment, Color color)
    {
        var text = parent.AddText(new Info(name, 0, 0, share * parent.RectTransform.sizeDelta.x, size * 1.6f)
        {
            Anchor = new Vector2(x, y), Pivot = new Vector2(0.5f, 0.5f)
        }, "", size, alignment).Text;
        // Without the game's localizer, which would turn "Time" into its own "Time:"
        EditorRows.SetText(text, value);
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.4f;
        text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.color = color;
    }
}
