using CustomBossChallenge.Api;
using System;
using System.Collections.Generic;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Patches;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// What a game with a different boss per tier shows besides the game's own boss panel: the panel's portraits follow
/// the tier's boss, a line-up of every tier's boss (defeated ones greyed and ticked, the one alive framed) that can be
/// folded away, and a banner that names each boss when it arrives
/// </summary>
public static class BossHud
{
    public const string LineupName = "CustomBossLineup";
    public const string BannerName = "CustomBossArrival";
    public const float CheckInterval = 0.25f;
    public const float BannerSeconds = 3.5f;
    private const float FadeSeconds = 0.4f;

    public static readonly Color Defeated = new(0.35f, 0.35f, 0.35f, 0.85f);
    public static readonly Color CurrentFrame = new(1f, 0.82f, 0.15f);

    /// <summary>
    /// Whether the line-up is unfolded; remembered between games in MelonLoader's preferences
    /// </summary>
    private static MelonPreferences_Entry<bool>? showLineup;

    public static bool LineupShown
    {
        get => (showLineup ??= Preferences()).Value;
        set => (showLineup ??= Preferences()).Value = value;
    }

    private static MelonPreferences_Entry<bool> Preferences() =>
        MelonPreferences.CreateCategory(nameof(CustomBossChallenge)).CreateEntry("ShowBossLineup", true);

    public sealed class Cell
    {
        public ModHelperPanel Panel = null!;
        public ModHelperImage Frame = null!;
        public ModHelperImage Portrait = null!;
        public ModHelperImage Tick = null!;
        public ModHelperText Tier = null!;
    }

    /// <summary>
    /// The line-up, or null outside a game with a different boss per tier
    /// </summary>
    public static ModHelperPanel? Lineup => lineup != null && lineup.gameObject != null ? lineup : null;

    public static List<Cell> Cells { get; } = new();
    public static ModHelperButton? Fold { get; private set; }
    public static ModHelperPanel? Banner => banner != null && banner.gameObject != null ? banner : null;
    public static ModHelperText? BannerText { get; private set; }

    private static ModHelperPanel? lineup;
    private static ModHelperPanel? banner;
    private static ModHelperImage? bannerPortrait;
    private static float bannerStart = -100;
    private static float nextCheck;
    private static int lineupTiers;

    static BossHud() => MixedBosses.Spawned += OnSpawned;

    /// <summary>
    /// The small boss portrait the game's boss panel uses, like "LychBtn"
    /// </summary>
    public static string HudIcon(BossType boss, bool elite = false) => boss switch
    {
        BossType.Bloonarius => VanillaSprites.BloonariusBtn,
        BossType.Lych => VanillaSprites.LychBtn,
        BossType.Vortex => VanillaSprites.VortexBtn,
        BossType.Dreadbloon => VanillaSprites.DreadbloonBtn,
        BossType.Phayze => VanillaSprites.PhayzeBtn,
        BossType.Blastapopoulos => VanillaSprites.BlastapopoulosBtn,
        BossType.Diamondback => VanillaSprites.DiamondbackBtn,
        // A boss from a mod brings its own icon, or has its host's (#372)
        _ when BossList.IsMissing(boss) => VanillaSprites.BossChallenge,
        _ when BossList.IsModBoss(boss) => Api.BossLooks.HudIcon(boss, elite) ?? HudIcon(BossList.Host(boss), elite),
        _ => Menus.BossEditorSection.MissingSprite(boss, "HUD icon")
    };

    /// <summary>
    /// A boss's name for the banner, e.g. "Elite Lych", with Elite where the language puts it, like "Lych Élite"
    /// </summary>
    public static string Name(BossType boss, bool elite) => elite ? Texts.EliteBoss.T(BossList.Name(boss)) : BossList.Name(boss);

    private static BossOptions? MixedOptions =>
        CustomBossState.IsActive && CustomBossState.ActiveOptions is {Mixed: true} options ? options : null;

    private static BossBloonManager? Manager => InGame.instance?.bridge?.Simulation?.map?.spawner?.bossBloonManager;

    /// <summary>
    /// The boss panel shows the portrait of the tier's boss: the one alive, or between bosses the next one, or a die
    /// while that one is a secret
    /// </summary>
    public static void ShowPortraits(BossUI ui)
    {
        // Also a game with only a mod's boss, which the game's panel would show as the boss it is made from (#25)
        var options = CustomBossState.IsActive && CustomBossState.ActiveOptions is { } active && MixedBosses.SetsType(active)
            ? active
            : null;
        var manager = Manager;
        if (options == null || manager == null) return;

        var tier = MixedBosses.ShownTier(manager, options);
        var (boss, elite) = options.BossOf(tier);
        var icon = MixedBosses.IsSecret(manager, options, tier) ? VanillaSprites.RandomIcon : HudIcon(boss, elite);
        if (ui.bossImg != null) ui.bossImg.SetSprite(icon);
        if (ui.arriveBossImg != null) ui.arriveBossImg.SetSprite(icon);
    }

    /// <summary>
    /// The countdown between bosses in a custom boss game, with the tier that comes next and how many there are, e.g.
    /// "Tier 3/6 Appears In: 5 Rounds" (#307); null in any other game, which keeps the game's own. It names no boss,
    /// so a Random boss stays a secret.
    /// </summary>
    public static string? ArrivalText(int rounds)
    {
        if (!CustomBossState.IsActive || CustomBossState.ActiveOptions is not { } options) return null;
        var tiers = TierMath.ClampTiers(options.Tiers);
        var next = Math.Clamp(CustomBossState.HighestDefeatedTier + 1, TierMath.MinTiers, tiers);
        return rounds == 1 ? Texts.TierAppearsInOneRound.T(next, tiers) : Texts.TierAppearsIn.T(next, tiers, rounds);
    }

    /// <summary>
    /// Puts <see cref="ArrivalText"/> in the boss panel's countdown, in a custom boss game
    /// </summary>
    public static void ShowArrival(BossUI ui, int rounds)
    {
        if (ArrivalText(rounds) is not { } text || ui.bossArrivalTxt == null) return;
        FitArrival(ui.bossArrivalTxt, text);
    }

    /// <summary>
    /// The space the countdown keeps free at its right, inside the panel's background: the game's box ends right at the
    /// background's edge, which the longer text reaches
    /// </summary>
    public const float ArrivalPadding = 40;

    /// <summary>
    /// Puts the countdown in its box, inside the background, as large as it gets: on one line, or on two after the
    /// colon, "Уровень 1/6 появится через:" over "20 раундов", when that is larger. Either way it shrinks rather than
    /// runs out. Arabic, which the game keeps reversed, stays on one line.
    /// </summary>
    internal static void FitArrival(TMP_Text box, string text)
    {
        box.margin = new Vector4(0, 0, ArrivalPadding, 0);
        box.textWrappingMode = TextWrappingModes.NoWrap;
        box.enableAutoSizing = true;
        box.fontSizeMin = Math.Min(box.fontSizeMin, box.fontSizeMax * 0.5f);

        var colon = text.IndexOfAny(new[] {':', '：'});
        if (colon > 0 && colon < text.Length - 1 && !LanguageText.RightToLeft)
        {
            var broken = text[..(colon + 1)] + "\n" + text[(colon + 1)..].TrimStart();
            if (FittedScale(box, broken) > FittedScale(box, text)) text = broken;
        }
        // The game lays its Arabic countdown out right to left, which turns the text around once more: it is given
        // reversed, as the game keeps its own, or it shows backwards (#432)
        box.SetText(LanguageText.RightToLeft && box.isRightToLeftText ? RichText.ForRightToLeft(text) : text);
    }

    /// <summary>How far the text has to shrink from the box's largest size to fit it, at most 1</summary>
    private static float FittedScale(TMP_Text box, string text)
    {
        var (auto, size) = (box.enableAutoSizing, box.fontSize);
        box.enableAutoSizing = false;
        box.fontSize = box.fontSizeMax;
        var preferred = box.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity);
        box.enableAutoSizing = auto;
        box.fontSize = size;
        var rect = box.rectTransform.rect;
        return Math.Min(1, Math.Min((rect.width - ArrivalPadding) / preferred.x, rect.height / preferred.y));
    }

    /// <summary>
    /// The defeat screen shows the boss of the tier being played, the one alive or else the next one: a die while that
    /// one is a secret, with the Elite glow behind it for a Random Elite tier, like the line-up (#283). The screen is
    /// reused, so the glow is switched off again otherwise.
    /// </summary>
    public static void ShowDefeatPortrait(Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen screen)
    {
        var icon = screen.bossIcon;
        if (icon == null) return;
        var tier = DefeatSecretTier();
        if (tier > 0) icon.SetSprite(VanillaSprites.RandomIcon);
        BossEditorSection.ShowEliteGlow(icon, tier > 0 && MixedOptions!.BossOf(tier).Elite);
    }

    /// <summary>The tier whose boss the defeat screen hides behind a die; 0 when it shows the boss</summary>
    internal static int DefeatSecretTier()
    {
        var options = MixedOptions;
        var manager = Manager;
        if (options == null || manager == null) return 0;
        var tier = MixedBosses.ShownTier(manager, options);
        return MixedBosses.IsSecret(manager, options, tier) ? tier : 0;
    }

    /// <summary>
    /// Builds, refreshes or removes the line-up and fades the banner; called every frame
    /// </summary>
    /// <param name="now">Look now, not only every <see cref="CheckInterval"/></param>
    public static void Update(bool now = false)
    {
        UpdateBanner();
        if (!now && Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckInterval;

        var options = MixedOptions;
        var manager = Manager;
        var ui = options != null && manager != null ? BossUi() : null;
        if (ui == null || options == null || manager == null)
        {
            if (Lineup != null) Object.Destroy(Lineup.gameObject);
            if (Banner != null) Object.Destroy(Banner.gameObject);
            lineup = null;
            banner = null;
            return;
        }

        var tiers = TierMath.ClampTiers(options.Tiers);
        if (Lineup == null || lineupTiers != tiers)
        {
            BuildLineup(Canvas(ui), tiers);
            shownState = null;
        }

        // Only what changed since the last look is drawn again (#183)
        var state = new LineupState(options, tiers, LineupShown, manager.CurrentBoss != null ? MixedBosses.ShownTier(manager, options) : 0,
            CustomBossState.HighestDefeatedTier, MixedBosses.ArrivedTier(manager));
        if (state == shownState) return;
        shownState = state;
        Refresh(options, manager);
    }

    /// <summary>
    /// What the line-up shows: the setup, whether it is unfolded, the tier alive, the tiers beaten and the highest
    /// that has arrived, which decides the secret ones
    /// </summary>
    private readonly record struct LineupState(BossOptions Options, int Tiers, bool Shown, int Alive, int Defeated, int Arrived);

    private static LineupState? shownState;

    /// <summary>
    /// How often the line-up was drawn again this session, for the tests (#183)
    /// </summary>
    internal static int Refreshes { get; private set; }

    /// <summary>
    /// The game's boss panel, looked for in the scene only when the one found before is gone with its match
    /// </summary>
    private static BossUI? bossUi;

    private static BossUI? BossUi()
    {
        if (bossUi == null) bossUi = Object.FindObjectOfType<BossUI>();
        return bossUi != null ? bossUi : null;
    }

    /// <summary>
    /// The canvas the game's boss panel is on, so the line-up scales with the rest of the game's interface
    /// </summary>
    private static RectTransform Canvas(BossUI ui) =>
        ui.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();

    /// <summary>
    /// The size of one tier's cell, so even 10 tiers stay well within the screen's height
    /// </summary>
    private static float CellSize(RectTransform canvas, int tiers) =>
        Math.Min(canvas.rect.height * 0.075f, canvas.rect.height * 0.62f / tiers);

    private static void BuildLineup(RectTransform canvas, int tiers)
    {
        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        if (Lineup != null) Object.Destroy(Lineup.gameObject);
        Cells.Clear();
        lineupTiers = tiers;

        var cell = CellSize(canvas, tiers);
        var header = cell * 0.55f;
        var width = cell * 1.5f;
        lineup = ModHelperPanel.Create(new Info(LineupName, cell * 0.25f, 0, width, header + cell * tiers + cell * 0.2f)
        {
            Anchor = new Vector2(0, 0.5f), Pivot = new Vector2(0, 0.5f)
        }, VanillaSprites.BlueInsertPanelRound);
        lineup.transform.SetParent(canvas, false);

        Fold = lineup.AddButton(new Info("Fold", 0, 0, width, header)
        {
            Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 1)
        }, VanillaSprites.BlueInsertPanelRound, new Action(() =>
        {
            LineupShown = !LineupShown;
            nextCheck = 0;
        }));
        var label = Fold.AddText(new Info("Label", InfoPreset.FillParent), "", header * 0.5f);
        label.Text.enableAutoSizing = true;
        label.Text.fontSizeMin = header * 0.25f;
        label.Text.fontSizeMax = header * 0.5f;

        for (var tier = 1; tier <= tiers; tier++)
        {
            var y = -header - (tier - 0.5f) * cell;
            var panel = lineup.AddPanel(new Info($"Tier{tier}", 0, y, width, cell)
            {
                Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 0.5f)
            });
            var frame = panel.AddImage(new Info("Frame", cell * 0.18f, 0, cell * 0.98f, cell * 0.98f), VanillaSprites.SmallSquareWhiteGradient);
            frame.Image.color = CurrentFrame;
            var portrait = panel.AddImage(new Info("Portrait", cell * 0.18f, 0, cell * 0.86f, cell * 0.86f), VanillaSprites.BossChallenge);
            var tick = panel.AddImage(new Info("Tick", cell * 0.45f, -cell * 0.25f, cell * 0.45f, cell * 0.45f), VanillaSprites.TickGreenIcon);
            var text = panel.AddText(new Info("Tier", -width / 2 + cell * 0.24f, 0, cell * 0.5f, cell * 0.6f), $"{tier}", cell * 0.4f);
            foreach (var image in new[] {frame.Image, portrait.Image, tick.Image}) image.raycastTarget = false;
            text.Text.raycastTarget = false;
            Cells.Add(new Cell {Panel = panel, Frame = frame, Portrait = portrait, Tick = tick, Tier = text});
        }
    }

    private static void Refresh(BossOptions options, BossBloonManager manager)
    {
        Refreshes++;
        var shown = LineupShown;
        var rect = Lineup!.RectTransform;
        var cell = Cells.Count > 0 ? Cells[0].Panel.RectTransform.sizeDelta.y : 0;
        var header = Fold!.RectTransform.sizeDelta.y;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, shown ? header + cell * Cells.Count + cell * 0.2f : header);
        EditorRows.SetText(Fold.GetComponentInChildren<TMP_Text>(),
            $"{Texts.BossLineup.T()} {(shown ? TierStrip.HigherMark : TierStrip.LowerMark)}");

        var alive = manager.CurrentBoss != null ? MixedBosses.ShownTier(manager, options) : 0;
        for (var i = 0; i < Cells.Count; i++)
        {
            var tier = i + 1;
            var cellParts = Cells[i];
            cellParts.Panel.gameObject.SetActive(shown);
            if (!shown) continue;

            var (boss, elite) = options.BossOf(tier);
            var defeated = tier <= CustomBossState.HighestDefeatedTier;
            var secret = MixedBosses.IsSecret(manager, options, tier);
            cellParts.Portrait.Image.SetSprite(secret ? VanillaSprites.RandomIcon : BossEditorSection.Portrait(boss, elite));
            BossEditorSection.ShowEliteGlow(cellParts.Portrait, secret && elite);
            cellParts.Portrait.Image.color = defeated ? Defeated : Color.white;
            cellParts.Tick.gameObject.SetActive(defeated);
            cellParts.Frame.gameObject.SetActive(tier == alive);
            cellParts.Tier.Text.color = tier == alive ? CurrentFrame : Color.white;
        }
    }

    private static void OnSpawned(int tier)
    {
        var options = MixedOptions;
        if (options == null || CustomBossState.Resuming) return;

        var ui = BossUi();
        if (ui == null) return;
        if (Banner == null) BuildBanner(Canvas(ui));

        var (boss, elite) = options.BossOf(tier);
        BannerText!.SetText(Texts.TierArrives.T(tier, Name(boss, elite)));
        bannerPortrait!.Image.SetSprite(BossEditorSection.Portrait(boss, elite));
        bannerStart = Time.unscaledTime;
        Banner!.gameObject.SetActive(true);
        UpdateBanner();
    }

    private static void BuildBanner(RectTransform canvas)
    {
        // Mod Helper leaves an empty text asset behind for every component (#235)
        using var leftovers = new ModHelperLeftovers();
        var height = canvas.rect.height * 0.1f;
        var width = height * 7;
        // Under the boss's bars, the DPS below them and the ranked times, on every screen format
        banner = ModHelperPanel.Create(new Info(BannerName, 0, -canvas.rect.height * 0.315f, width, height)
        {
            Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 0.5f)
        }, VanillaSprites.MainBGPanelBlue);
        banner.transform.SetParent(canvas, false);
        var group = banner.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        bannerPortrait = banner.AddImage(new Info("Portrait", -width / 2 + height * 0.65f, 0, height * 0.9f, height * 0.9f),
            VanillaSprites.BossChallenge);
        BannerText = banner.AddText(new Info("Text", height * 0.6f, 0, width - height * 1.6f, height * 0.8f), "", height * 0.42f);
        BannerText.Text.enableAutoSizing = true;
        BannerText.Text.fontSizeMin = height * 0.2f;
        BannerText.Text.fontSizeMax = height * 0.42f;
        BannerText.Text.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>
    /// Fades the banner in, holds it and fades it out again
    /// </summary>
    private static void UpdateBanner()
    {
        if (Banner == null || !Banner.gameObject.activeSelf) return;
        var age = Time.unscaledTime - bannerStart;
        if (age > BannerSeconds)
        {
            Banner.gameObject.SetActive(false);
            return;
        }

        var alpha = Math.Min(Math.Min(age / FadeSeconds, (BannerSeconds - age) / FadeSeconds), 1);
        Banner.GetComponent<CanvasGroup>().alpha = alpha;
    }
}
