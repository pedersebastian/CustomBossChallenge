using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Unity;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomBossChallenge.Menus;

/// <summary>
/// A row of small cards, one per boss tier, showing the round each tier arrives on and the speed and health it will
/// have. Values above the normal game are orange with ▲, values below it blue with ▼, so the effect of every boss
/// option shows at a glance, also to players who can't tell the colours apart (issue #18).
/// <br/>
/// In Advanced Mode, every card shows its tier's boss and how many skulls it has, and is a button that opens the
/// <see cref="TierBossPicker"/>.
/// <br/>
/// The pause screen's Rules panel shows a read-only strip (#147): no buttons, no warnings, and a boss picked at random
/// stays a secret until it arrives.
/// </summary>
public sealed class TierStrip
{
    public const float Height = 350;
    public const float CardHeight = 320;
    public const float NoteHeight = 46;

    /// <summary>
    /// The row's height while it also shows one warning line, like the health cap line
    /// </summary>
    public const float CappedHeight = 430;

    /// <summary>
    /// What each further warning line adds to the row's height
    /// </summary>
    public const float NoteStep = 50;

    /// <summary>The font size of the warning lines, and the smallest they shrink to before a line wraps in two</summary>
    public const float NoteFontSize = 40;
    public const float NoteMinFontSize = 32;

    /// <summary>A warning too long for one line gets at most this many</summary>
    public const int MaxNoteRows = 2;

    /// <summary>
    /// One line for each kind of <see cref="SetupWarning"/>, so a new kind gets its own line too (#170)
    /// </summary>
    public static readonly int MaxNotes = Enum.GetValues<SetupWarning>().Length;

    public const string NoteName = "Warning";
    public const float MaxCardWidth = 330;
    public const float CardGap = 12;
    public const string CardName = "Tier";

    public static readonly Color Higher = new(1f, 0.62f, 0.2f);
    public static readonly Color Lower = new(0.45f, 0.8f, 1f);
    public static readonly Color Same = Color.white;

    public const string EditMarker = "Edit";
    public const string SkullsMarker = "Skulls";

    /// <summary>
    /// After a value above or below the normal game, like the website's Tier Preview, so it doesn't rely on colour.
    /// The game's font has ▲ but no ▼, so ▼ is the same triangle turned upside down.
    /// </summary>
    public const string HigherMark = "▲";
    public const string LowerMark = "<rotate=180>▲</rotate>";

    public GameObject Row { get; }

    /// <summary>
    /// The cards, for tiers 1 to 10
    /// </summary>
    public List<Card> Cards { get; } = new();

    /// <summary>
    /// The warning lines under the cards (issue #70), like the most health a tier can have while a tier is held to
    /// it. Only as many as there are warnings are shown, top to bottom in the order of <see cref="SetupWarning"/>.
    /// </summary>
    public List<ModHelperText> Notes { get; } = new();

    /// <summary>
    /// The warnings the lines show now
    /// </summary>
    public List<Warning> Warnings { get; private set; } = new();

    /// <summary>
    /// How often a strip was shown this session, for the tests (#184)
    /// </summary>
    internal static int Shows { get; private set; }

    private readonly ModHelperPanel strip;

    /// <summary>
    /// A strip that only shows the tiers, like in the Rules panel: its cards are no buttons and it has no warnings
    /// </summary>
    public bool ReadOnly { get; }

    /// <summary>The strip's panel, which a read-only strip's owner may move</summary>
    public ModHelperPanel Panel => strip;

    /// <summary>
    /// The difficulty rating under the strip (#263), shown with the warnings: never on a read-only strip
    /// </summary>
    public DifficultyStars? Difficulty { get; set; }

    /// <summary>
    /// A card was clicked while the tiers can have bosses of their own, with its tier
    /// </summary>
    public Action<int>? CardClicked { get; set; }

    public sealed class Card
    {
        public ModHelperPanel Panel = null!;
        public ModHelperText Tier = null!;
        public ModHelperImage Portrait = null!;
        public ModHelperText Round = null!;
        public ModHelperText Speed = null!;
        public ModHelperText Health = null!;

        /// <summary>
        /// Opens the tier's boss picker; only usable while the tiers can have bosses of their own. None on a read-only
        /// strip.
        /// </summary>
        public Button? Button;

        /// <summary>
        /// The small pencil in the corner that shows the card can be clicked
        /// </summary>
        public ModHelperImage Edit = null!;

        /// <summary>
        /// A skull with the number of skulls the tier's boss has under it, at the card's left; only in Advanced Mode,
        /// where the bosses and so their skulls differ between tiers
        /// </summary>
        public ModHelperPanel Skulls = null!;
        public ModHelperText SkullCount = null!;
    }

    /// <summary>The two value lines of a card</summary>
    public enum Line
    {
        Speed,
        Health
    }

    /// <summary>How long a line stays lifted after its slider moves, in seconds, and how much bigger it gets</summary>
    public const float FlashTime = 0.6f;
    public const float FlashScale = 1.25f;

    /// <summary>
    /// The line that was last lifted, and the tier when only one card's was, for the tests: null when no line has been
    /// </summary>
    public (Line Line, int? Tier)? LastFlash { get; private set; }

    /// <summary>Whether a line is lifted right now</summary>
    public bool Flashing { get; private set; }

    private float flashStart;
    private int flashGeneration;

    /// <summary>
    /// Briefly makes <paramref name="line"/> bigger on every card, or only on <paramref name="tier"/>'s, so it shows
    /// which of a card's values a slider changes: Boss Speed and Boss Health look much alike (#306). Moving the slider
    /// again starts it over.
    /// </summary>
    public void Flash(Line line, int? tier = null)
    {
        if (ReadOnly) return;
        LastFlash = (line, tier);
        flashStart = Time.unscaledTime;
        // A new flash ends the one before, so a line never stays lifted when the other one is moved
        flashGeneration++;
        Flashing = true;
        MelonLoader.MelonCoroutines.Start(Lift(line, tier, flashGeneration));
    }

    private System.Collections.IEnumerator Lift(Line line, int? tier, int generation)
    {
        while (generation == flashGeneration)
        {
            var age = Time.unscaledTime - flashStart;
            if (strip == null) yield break;
            // Up and back down again, smoothly
            var scale = age >= FlashTime ? 1 : 1 + (FlashScale - 1) * Mathf.Sin(age / FlashTime * Mathf.PI);
            for (var i = 0; i < Cards.Count; i++)
            {
                var card = Cards[i];
                var lifted = tier == null || tier == i + 1;
                card.Speed.transform.localScale = Vector3.one * (line == Line.Speed && lifted ? scale : 1);
                card.Health.transform.localScale = Vector3.one * (line == Line.Health && lifted ? scale : 1);
            }
            if (age >= FlashTime)
            {
                Flashing = false;
                yield break;
            }
            yield return null;
        }
    }

    public TierStrip(GameObject row, bool readOnly = false)
    {
        Row = row;
        ReadOnly = readOnly;
        var rect = row.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, Height);

        strip = ModHelperPanel.Create(EditorRows.ControlInfo("TierStrip", EditorRows.ControlWidth, Height - 10),
            VanillaSprites.BlueInsertPanelRound);
        strip.transform.SetParent(row.transform, false);

        for (var tier = 1; tier <= TierMath.MaxTiers; tier++)
        {
            var card = new Card
            {
                Panel = ModHelperPanel.Create(new Info($"{CardName}{tier}", 0, 0, MaxCardWidth, CardHeight)
                {
                    Anchor = new Vector2(0, 0.5f), Pivot = new Vector2(0.5f, 0.5f)
                }, VanillaSprites.BlueInsertPanelRound)
            };
            card.Panel.transform.SetParent(strip.transform, false);

            // The tier at the top and its round on the line below, so even T10 R1000 fits a narrow card
            // The boxes are taller than the font, so auto-sizing only shrinks the text for width, on narrow cards
            card.Tier = card.Panel.AddText(new Info("Tier", 0, -4, MaxCardWidth, 70)
            {
                Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 1)
            }, $"T{tier}", 52, TextAlignmentOptions.Top);
            card.Round = card.Panel.AddText(new Info("Round", 0, -58, MaxCardWidth, 60)
            {
                Anchor = new Vector2(0.5f, 1), Pivot = new Vector2(0.5f, 1)
            }, "", 40, TextAlignmentOptions.Top);
            foreach (var text in new[] { card.Tier, card.Round })
            {
                text.Text.enableAutoSizing = true;
                text.Text.fontSizeMin = 24;
                text.Text.fontSizeMax = text.Text.fontSize;
                text.Text.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Later tiers get a slightly bigger portrait, so the strip reads as a climb
            var size = 84 + tier * 6;
            card.Portrait = card.Panel.AddImage(new Info("Portrait", 0, -3, size, size), VanillaSprites.BossTiersIconSmall);
            // Taller than the font like the tier and round, so auto-sizing only shrinks them for width. The lines are a
            // little apart even in fonts with tall letters, and with ▲ (#234)
            card.Speed = card.Panel.AddText(new Info("Speed", 0, -85, 300, 80), "", 54);
            card.Health = card.Panel.AddText(new Info("Health", 0, -139, 300, 80), "", 54);
            foreach (var text in new[] { card.Speed, card.Health })
            {
                text.Text.enableAutoSizing = true;
                text.Text.fontSizeMin = 30;
                text.Text.fontSizeMax = text.Text.fontSize;
                text.Text.textWrappingMode = TextWrappingModes.NoWrap;
            }

            var cardTier = tier;
            if (!readOnly)
            {
                var button = card.Panel.gameObject.AddComponent<Button>();
                button.targetGraphic = card.Panel.GetComponent<Image>();
                button.onClick.AddListener(Listeners.Wrap(() => CardClicked?.Invoke(cardTier)));
                card.Button = button;
            }
            card.Edit = card.Panel.AddImage(new Info(EditMarker, -6, -6, 64, 64)
            {
                Anchor = new Vector2(1, 1), Pivot = new Vector2(1, 1)
            }, VanillaSprites.EditBtn);
            card.Edit.Image.raycastTarget = false;
            card.Edit.gameObject.SetActive(!readOnly);

            card.Skulls = card.Panel.AddPanel(new Info(SkullsMarker, 6, -8, 56, 104)
            {
                Anchor = new Vector2(0, 0.5f), Pivot = new Vector2(0, 0.5f)
            });
            card.Skulls.AddImage(new Info("Icon", 0, 26, 50, 50), VanillaSprites.CrossboneSkull).Image.raycastTarget = false;
            // Taller than the font, so a font with tall lines still shows the number (#234)
            card.SkullCount = card.Skulls.AddText(new Info("Count", 0, -26, 56, 70), "", 44);
            card.SkullCount.Text.textWrappingMode = TextWrappingModes.NoWrap;
            card.SkullCount.Text.overflowMode = TextOverflowModes.Overflow;
            card.SkullCount.Text.raycastTarget = false;

            Cards.Add(card);
        }

        for (var i = 0; i < MaxNotes; i++)
        {
            var note = strip.AddText(new Info(NoteName + i, 0, 18, EditorRows.ControlWidth - 40, NoteHeight)
            {
                Anchor = new Vector2(0.5f, 0), Pivot = new Vector2(0.5f, 0)
            }, "", NoteFontSize, TextAlignmentOptions.Center);
            note.Text.color = Higher;
            // Long warnings wrap onto a second line (NoteRows), and only shrink if they don't fit on two
            note.Text.enableAutoSizing = true;
            note.Text.fontSizeMin = 24;
            note.Text.fontSizeMax = NoteFontSize;
            note.Text.textWrappingMode = TextWrappingModes.NoWrap;
            note.gameObject.SetActive(false);
            Notes.Add(note);
        }
    }

    /// <summary>
    /// The row's height with <paramref name="lines"/> lines of warning text, counting a warning on two lines twice
    /// </summary>
    public static float HeightFor(int lines) => lines <= 0 ? Height : CappedHeight + (lines - 1) * NoteStep;

    /// <summary>How many lines each shown warning takes, top first</summary>
    public List<int> NoteRows { get; } = new();

    /// <summary>The lines of warning text the row has room for</summary>
    public int TextRows => NoteRows.Sum();

    /// <summary>
    /// Whether <paramref name="note"/>'s text fits on one line without shrinking below <see cref="NoteMinFontSize"/>;
    /// otherwise it gets <see cref="MaxNoteRows"/> lines
    /// </summary>
    private static int RowsFor(ModHelperText note)
    {
        var text = note.Text;
        var size = text.fontSize;
        text.enableAutoSizing = false;
        text.fontSize = NoteMinFontSize;
        var preferred = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity);
        text.fontSize = size;
        text.enableAutoSizing = true;
        // A font with taller letters, like Arabic's, can be too high for one line even when the text is short enough
        return preferred.x <= note.RectTransform.sizeDelta.x && preferred.y <= NoteHeight ? 1 : MaxNoteRows;
    }

    /// <summary>
    /// Cards share the strip's width, centered, but never get wider than <see cref="MaxCardWidth"/>. With the health
    /// warning lines the row grows and the cards stay at its top, above the lines.
    /// </summary>
    private void LayOut(int tiers, int lines)
    {
        NoteRows.Clear();
        for (var i = 0; i < lines; i++) NoteRows.Add(RowsFor(Notes[i]));
        var rows = TextRows;
        var height = HeightFor(rows);
        var rowRect = Row.GetComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, height);
        strip.RectTransform.sizeDelta = new Vector2(strip.RectTransform.sizeDelta.x, height - 10);

        // Bottom up: each line sits above the ones after it, a warning on two lines takes two steps
        var below = 0;
        for (var i = Notes.Count - 1; i >= 0; i--)
        {
            var note = Notes[i];
            note.gameObject.SetActive(i < lines);
            if (i >= lines) continue;
            var noteRows = NoteRows[i];
            note.Text.textWrappingMode = noteRows > 1 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            // A line of text at full size is a bit taller than a step, so a wrapped warning also takes the gap below it
            note.RectTransform.sizeDelta = new Vector2(note.RectTransform.sizeDelta.x,
                noteRows > 1 ? noteRows * NoteStep + 16 : NoteHeight);
            // A wrapped warning sits a little higher, where there is room, so its second line keeps clear of the next
            // warning's letters in fonts with long tails, like Russian's
            note.RectTransform.anchoredPosition = new Vector2(0, (noteRows > 1 ? 8 : 18) + below * NoteStep);
            below += noteRows;
        }

        var y = rows > 0 ? (height - 10 - CardHeight) / 2 - 8 : 0;
        var slot = Math.Min(EditorRows.ControlWidth / tiers, MaxCardWidth + CardGap);
        var left = (EditorRows.ControlWidth - slot * tiers) / 2;
        for (var i = 0; i < tiers; i++)
        {
            var cardRect = Cards[i].Panel.RectTransform;
            cardRect.anchoredPosition = new Vector2(left + (i + 0.5f) * slot, y);
            cardRect.sizeDelta = new Vector2(slot - CardGap, CardHeight);

            // The text shrinks to the card instead of running into the next one
            foreach (var text in new[] { Cards[i].Tier, Cards[i].Round, Cards[i].Speed, Cards[i].Health })
            {
                text.RectTransform.sizeDelta = new Vector2(slot - CardGap - 16, text.RectTransform.sizeDelta.y);
            }
        }
    }

    /// <summary>
    /// Shows the tiers <paramref name="options"/> asks for, with the boss multipliers from <paramref name="dcm"/>.
    /// Returns whether the row changed height, so the section must be laid out again.
    /// </summary>
    /// <param name="secret">
    /// Whether a tier's boss is still a secret, like a boss picked at random that has not arrived yet: its card shows
    /// the die and no health or skulls, which would give the boss away
    /// </param>
    public bool Show(BossOptions options, DailyChallengeModel? dcm, Func<int, bool>? secret = null)
    {
        Shows++;
        var height = Row.GetComponent<RectTransform>().sizeDelta.y;
        var tiers = TierMath.ClampTiers(options.Tiers);
        var game = Game.instance?.model;
        // The cards and the warnings both look at the boss models, so they are looked up once (#184)
        var facts = Facts(options, dcm, game);
        var values = Values(options, dcm, game, facts);

        for (var i = 0; i < Cards.Count; i++)
        {
            var card = Cards[i];
            card.Panel.gameObject.SetActive(i < tiers);
            if (i >= tiers) continue;

            var value = values[i];
            var entry = options.EntryOf(i + 1);
            var (boss, elite) = options.BossOf(i + 1);
            var hidden = secret?.Invoke(i + 1) ?? false;
            card.Portrait.Image.SetSprite(entry.IsRandom || hidden ? VanillaSprites.RandomIcon : BossEditorSection.Portrait(boss, elite));
            BossEditorSection.ShowEliteGlow(card.Portrait, entry.IsRandom && entry.Elite);
            if (card.Button != null) card.Button.interactable = options.Mixed;
            card.Edit.gameObject.SetActive(options.Mixed && !ReadOnly);
            card.Skulls.gameObject.SetActive(options.Mixed);
            card.SkullCount.SetText(hidden ? "?" : value.Skulls?.ToString(CultureInfo.InvariantCulture) ?? "?");
            card.Round.SetText($"R{value.Round}");
            Paint(card.Speed, $"×{value.Speed.ToString("0.##", CultureInfo.InvariantCulture)}", value.Speed);
            Paint(card.Health, hidden ? "?" : value.Shown, hidden ? 1 : value.HealthFactor);
        }

        // The warnings are for the Boss Creator, before Play
        Warnings = ReadOnly ? new List<Warning>() : SetupWarnings.Check(facts);
        if (!ReadOnly) Difficulty?.Show(facts);
        for (var i = 0; i < Warnings.Count && i < Notes.Count; i++) EditorRows.SetText(Notes[i].Text, Texts.Warning(Warnings[i]));
        LayOut(tiers, Math.Min(Warnings.Count, Notes.Count));
        return !Mathf.Approximately(height, Row.GetComponent<RectTransform>().sizeDelta.y);
    }

    /// <summary>
    /// What a tier's card shows: the round it arrives on, its speed and health compared with the normal game (above 1
    /// is harder), and its health shortened like the game does, or "?" without the boss's model or for a Random tier.
    /// Also how many skulls it has, null for a Random tier.
    /// </summary>
    public readonly record struct CardValues(int Tier, int Round, double Speed, double HealthFactor, string Shown, bool Capped,
        int? Skulls);

    /// <summary>
    /// The cards for <paramref name="options"/> with the boss multipliers from <paramref name="dcm"/>. The website
    /// shows the same numbers, see WebDataTest.
    /// </summary>
    public static List<CardValues> Values(BossOptions options, DailyChallengeModel? dcm, GameModel? game) =>
        Values(options, dcm, game, Facts(options, dcm, game));

    /// <param name="facts">What <see cref="Facts"/> gives for the same setup</param>
    internal static List<CardValues> Values(BossOptions options, DailyChallengeModel? dcm, GameModel? game, SetupFacts facts)
    {
        var rounds = options.EffectiveSpawnRounds;
        var bossSpeed = dcm?.bloonModifiers?.bossSpeedMultiplier ?? 1;
        var bossHealth = dcm?.bloonModifiers?.healthMultipliers?.boss ?? 1;
        var cap = TierMath.MaxModelHealth(bossHealth);
        var values = new List<CardValues>();
        for (var tier = 1; tier <= TierMath.ClampTiers(options.Tiers); tier++)
        {
            // In Advanced Mode each tier has its own speed and health on top
            var tierSpeed = options.TierSpeedFactor(tier);
            var tierHealth = options.TierHealthFactor(tier);
            var speed = TierMath.SpeedFactor(tier, options.SpeedPerTier) * tierSpeed * bossSpeed;
            var health = TierMath.HealthFactor(tier, options.HealthPerTier) * tierHealth * bossHealth;
            var shown = "?";
            var capped = false;
            // The same health the warnings check against the game's limit
            if (SetupWarnings.ModelHealth(facts, tier) is { } model)
            {
                capped = model > cap;
                shown = FormatHealth(Math.Min(model, cap) * bossHealth);
            }

            values.Add(new CardValues(tier, rounds[tier - 1], speed, health, shown, capped,
                SkullStrip.TierSkulls(options, tier, game)?.Length));
        }

        return values;
    }

    private static void Paint(ModHelperText text, string value, double factor)
    {
        text.SetText(value + Mark(factor));
        text.Text.color = factor > 1.0001 ? Higher : factor < 0.9999 ? Lower : Same;
    }

    /// <summary>
    /// ▲ for a value above the normal game, ▼ below it, nothing for the same
    /// </summary>
    public static string Mark(double factor) => factor > 1.0001 ? HigherMark : factor < 0.9999 ? LowerMark : "";

    /// <summary>
    /// What <see cref="SetupWarnings"/> needs from <paramref name="dcm"/> and the boss models in
    /// <paramref name="game"/>; without them, the editor's defaults and no model values
    /// </summary>
    public static SetupFacts Facts(BossOptions options, DailyChallengeModel? dcm, GameModel? game)
    {
        var bases = new TierBase?[TierMath.ClampTiers(options.Tiers)];
        for (var tier = 1; tier <= bases.Length; tier++)
        {
            var source = options.SourceId(tier);
            if (game == null || !game.DoesBloonExist(source) || options.EntryOf(tier).IsRandom) continue;
            var model = game.GetBloon(source);
            // A mod boss with its own health and speed for tiers 6-10 (#467): its health is divided by the extra tiers'
            // factor, which the cards and warnings multiply back
            bases[tier - 1] = new TierBase(ExtraTierTables.HealthBase(options, tier) ?? model.maxHealth,
                ExtraTierTables.SpeedBase(options, tier) ?? model.speed);
        }

        var facts = new SetupFacts {Options = options, TierBases = bases};
        if (dcm == null) return facts;

        var modifiers = dcm.bloonModifiers;
        var health = modifiers?.healthMultipliers;
        var (noInstas, limitedPowers) = Creator.PastEventSetups.EventOnlyRules(dcm);
        // The towers, not the heroes, and those that can't be placed at all, for the difficulty rating (#263)
        int allTowers = 0, bannedTowers = 0;
        if (dcm.towers != null)
        {
            foreach (var tower in dcm.towers)
            {
                if (tower == null || tower.isHero) continue;
                allTowers++;
                if (tower.max == 0) bannedTowers++;
            }
        }

        return facts with
        {
            NoInstas = noInstas,
            LimitedPowers = limitedPowers,
            StartRound = dcm.startRules?.round ?? facts.StartRound,
            Difficulty = dcm.difficulty ?? facts.Difficulty,
            MapDifficulty = MapDifficulty(dcm.map),
            MapLength = MapLengths.Of(dcm.map),
            Mode = dcm.mode ?? facts.Mode,
            Lives = dcm.startRules?.lives ?? facts.Lives,
            Cash = dcm.startRules?.cash ?? facts.Cash,
            MaxTowers = dcm.maxTowers,
            MaxParagons = dcm.maxParagons,
            AllTowers = allTowers,
            BannedTowers = bannedTowers,
            BloonSpeed = modifiers?.speedMultiplier ?? 1,
            MoabSpeed = modifiers?.moabSpeedMultiplier ?? 1,
            BossSpeed = modifiers?.bossSpeedMultiplier ?? 1,
            BloonHealth = health?.bloons ?? 1,
            MoabHealth = health?.moabs ?? 1,
            BossHealth = health?.boss ?? 1,
            NoSelling = dcm.disableSelling,
            NoKnowledge = dcm.disableMK,
            NoPowers = dcm.disablePowers,
            AllCamo = modifiers?.allCamo ?? false,
            AllRegrow = modifiers?.allRegen ?? false,
            AllFortified = modifiers?.allFortified ?? false
        };
    }

    /// <summary>
    /// The group of <paramref name="map"/> in the game's map list, like "Expert", or "" when the game doesn't know it
    /// </summary>
    public static string MapDifficulty(string? map)
    {
        if (string.IsNullOrEmpty(map)) return "";
        var maps = Il2CppAssets.Scripts.Data.GameData.Instance?.mapSet?.Maps?.items;
        if (maps == null) return "";
        foreach (var details in maps)
        {
            if (details != null && details.id == map) return details.difficulty.ToString();
        }

        return "";
    }

    /// <summary>
    /// Health the way the game shortens big numbers, e.g. 950, 7.5k, 112k, 3.4M, 1.2B
    /// </summary>
    public static string FormatHealth(double health)
    {
        string Short(double value, string unit) =>
            (value < 10 ? value.ToString("0.#", CultureInfo.InvariantCulture) : value.ToString("0", CultureInfo.InvariantCulture)) + unit;

        return health switch
        {
            >= 1e9 => Short(health / 1e9, "B"),
            >= 1e6 => Short(health / 1e6, "M"),
            >= 1e3 => Short(health / 1e3, "k"),
            _ => Math.Round(health).ToString(CultureInfo.InvariantCulture)
        };
    }
}
