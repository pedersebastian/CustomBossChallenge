using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppTMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// How the run went, at the left of the victory and defeat screens of custom games (#72): for every tier that arrived its
/// rounds, how long its boss was alive and the lives left when it was beaten, then the free retries and the time played
/// </summary>
public static class RunStatsPanel
{
    public const string Name = "CustomBossRunStats";

    private const string None = "-";

    private const float Margin = 0.02f;
    private const float Width = 0.44f;
    private const float Line = 0.042f;
    private const float MaxHeight = 0.53f;

    /// <summary>From the middle of the screen to where the panel has to end: the card, and the box of the defeat screen</summary>
    private const float VictoryHalfWidth = 0.18f;
    private const float DefeatHalfWidth = 0.385f;

    private const float AboveBanner = 0.445f;

    /// <summary>Where the columns are, as shares of the panel's width: tier, rounds, time and lives</summary>
    private static readonly (float Center, float Width)[] Columns = {(0.09f, 0.14f), (0.34f, 0.32f), (0.64f, 0.26f), (0.88f, 0.2f)};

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
                run.Tier.ToString(), RunStats.Rounds(run), time is { } alive ? RankedTime.Format(alive) : None,
                run.Lives is { } lives ? ShownNumber.Grouped(lives) : None
            });
        }
        return rows;
    }

    /// <summary>Below the table: the whole run's</summary>
    public static List<(string Label, string Value)> Footer()
    {
        var stats = CustomBossRun.Stats;
        return new()
        {
            (Texts.StatsRetries.T(), ShownNumber.Grouped(stats.Retries)),
            (Texts.StatsPlayTime.T(), RunStats.PlayTime(stats.Seconds))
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
        if (!CustomBossState.IsActive) return null;

        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var canvas = screen.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>().rect;
        var table = Table();
        var footer = Footer();
        var rows = table.Count + footer.Count + 0.8f;
        // Smaller where it would reach the middle of a narrow screen, or with many tiers. All in shares of the height, which
        // the game's screens are sized by
        var defeat = screen.TryCast<BossDefeatScreen>() != null;
        var room = canvas.width / canvas.height / 2 - (defeat ? DefeatHalfWidth : VictoryHalfWidth) - Margin;
        var scale = Math.Clamp(Math.Min(room / Width, MaxHeight / (rows * Line)), 0.4f, 1);
        var line = canvas.height * Line * scale;
        var width = canvas.height * Width * scale;
        // Above the banner of the defeat screen, which is wider than the rest of it; beside the card of the victory screen
        var panel = ModHelperPanel.Create(new Info(Name, canvas.height * Margin, 0, width, line * rows)
        {
            Anchor = new Vector2(0, defeat ? AboveBanner : 0.5f), Pivot = new Vector2(0, defeat ? 0 : 0.5f)
        }, VanillaSprites.BlueInsertPanelRound);
        panel.transform.SetParent(screen.transform, false);
        panel.transform.SetAsLastSibling();
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        for (var row = 0; row < table.Count; row++)
        {
            for (var column = 0; column < Columns.Length; column++)
            {
                if (table[row][column] == "") continue;
                Text(panel, $"Cell{row}_{column}", table[row][column], Columns[column].Center, Columns[column].Width, line, row,
                    TextAlignmentOptions.Midline, row == 0 || column == 0);
            }
        }
        for (var i = 0; i < footer.Count; i++)
        {
            var row = table.Count + i + 0.2f;
            Text(panel, $"Label{i}", footer[i].Label, 0.35f, 0.6f, line, row, TextAlignmentOptions.MidlineLeft, true);
            Text(panel, $"Value{i}", footer[i].Value, 0.81f, 0.28f, line, row, TextAlignmentOptions.MidlineRight, false);
        }
        return panel;
    }

    private static void Text(ModHelperPanel panel, string name, string value, float center, float share, float line, float row,
        TextAlignmentOptions alignment, bool label)
    {
        var width = panel.RectTransform.sizeDelta.x;
        var size = line * 0.62f;
        var text = panel.AddText(new Info(name, center * width, -line * (row + 0.75f), share * width, line)
        {
            Anchor = new Vector2(0, 1), Pivot = new Vector2(0.5f, 0.5f)
        }, "", size, alignment).Text;
        // Without the game's localizer, which would turn "Time" into its own "Time:"
        EditorRows.SetText(text, value);
        text.enableAutoSizing = true;
        text.fontSizeMin = line * 0.25f;
        text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        if (label) text.color = BossHud.CurrentFrame;
    }
}
