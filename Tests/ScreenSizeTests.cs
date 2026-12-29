using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api.Testing;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Visuals;
using HarmonyLib;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using static CustomBossChallenge.Tests.LayoutChecks;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>
/// What the mod shows, looked at on every common screen format: on the screen, clear of the game's own controls and texts and
/// of the mod's other parts, with every text whole and large enough to read. The game's canvas scales with the screen, so
/// the aspect ratio is what matters and small sizes are enough. All problems are collected, so one run tells them all.
/// <para>
/// <see cref="LayoutTest"/> does the main menu and the Boss Creator, <see cref="RulesPanelAdvancedTest"/> the Rules panel, and
/// the tests here the rest. <c>Run-InGameTests.ps1 -Suite screens</c> runs them all. <c>CBC_RESOLUTIONS=1024x768</c> looks at
/// those sizes only, and <c>CBC_SCREENSHOTS=&lt;folder&gt;</c> also saves what was checked, in a windowed game.
/// </para>
/// </summary>
public abstract class ScreenSizeTestBase : ContinueTestBase
{
    /// <summary>The smallest letters may get, as a share of the screen's height: about 9 pixels at 1080</summary>
    private const float SmallestText = 0.0083f;

    private readonly List<string> problems = new();
    private (float Size, string Where) smallest = (float.MaxValue, "");

    private static (string Name, int Width, int Height)[] Sizes => ScreenshotTour.Resolutions is {Length: > 0} chosen
        ? chosen.Select(size => ($"{size.Width}x{size.Height}", size.Width, size.Height)).ToArray()
        : LayoutTest.Formats;

    /// <summary>Runs <paramref name="check"/> at every screen size, and puts the size back</summary>
    protected IEnumerator AtEachSize(Func<string, IEnumerator> check)
    {
        var (width, height, mode) = (UnityEngine.Screen.width, UnityEngine.Screen.height, UnityEngine.Screen.fullScreenMode);
        try
        {
            foreach (var (name, w, h) in Sizes)
            {
                yield return Resize(w, h, FullScreenMode.Windowed);
                yield return check(name);
            }
        }
        finally
        {
            UnityEngine.Screen.SetResolution(width, height, mode);
        }
        yield return Resize(width, height, mode);
    }

    private IEnumerator Resize(int width, int height, FullScreenMode mode)
    {
        UnityEngine.Screen.SetResolution(width, height, mode);
        yield return WaitFor(() => UnityEngine.Screen.width == width && UnityEngine.Screen.height == height, $"A screen of {width}x{height}", 5);
        // The game's own layout follows the screen a moment later
        yield return new WaitForSecondsRealtime(0.75f);
    }

    /// <summary>Fails with every problem found, if any</summary>
    protected void AssertNoProblems()
    {
        Log($"smallest text: {smallest.Size:0.0000} of the screen's height, {smallest.Where}");
        AssertEquals(string.Join("\n", problems.Distinct()), "", "Problems on some screen sizes");
    }

    protected void Expect(bool condition, string problem)
    {
        if (condition) return;
        problems.Add(problem);
        Log(problem);
    }

    /// <summary>A name in the picture's file name: 16:9 is no file name</summary>
    protected static IEnumerator Picture(string what, string size) => Screenshot($"{what}-{size.Replace(':', 'x')}");

    /// <summary>
    /// Each part is on the screen with whole texts inside it, and covers no other part, none of the game's controls and no
    /// text of the game's
    /// </summary>
    /// <param name="behind">What the parts may cover, by the start of its <c>canvas/name</c>: what lies behind a screen</param>
    /// <param name="gameTexts">Where the game's texts are that must stay readable, or null for none</param>
    protected void CheckParts(string at, IReadOnlyList<(string Name, RectTransform Part)> parts, Transform? gameTexts, string? behind = null)
    {
        Canvas.ForceUpdateCanvases();
        // The game keeps menus that are closed, like a tower's, half outside the screen
        var controls = OtherControls(parts.Select(own => (Transform) own.Part).ToArray())
            .Where(control => Inside(control.Rect, LayoutChecks.Screen) && (behind == null || !control.Name.StartsWith(behind, StringComparison.Ordinal))).ToList();
        for (var i = 0; i < parts.Count; i++)
        {
            var (name, part) = parts[i];
            var rect = DrawnRect(part);
            Expect(rect.width > 1 && Inside(rect, LayoutChecks.Screen), $"{at}: {name} ({Describe(rect)}) is not on the screen ({Describe(LayoutChecks.Screen)})");
            foreach (var (otherName, other) in parts.Skip(i + 1))
                Expect(!Overlap(rect, DrawnRect(other)), $"{at}: {name} ({Describe(rect)}) covers {otherName} ({Describe(DrawnRect(other))})");
            foreach (var (control, other) in controls)
                Expect(!Overlap(rect, other), $"{at}: {name} ({Describe(rect)}) covers {control} ({Describe(other)})");
            foreach (var text in gameTexts == null ? Enumerable.Empty<TMP_Text>() : gameTexts.GetComponentsInChildren<TMP_Text>())
            {
                if (!IsShown(text) || parts.Any(own => text.transform.IsChildOf(own.Part))) continue;
                var ink = InkRect(text);
                if (!Inside(ink, LayoutChecks.Screen) || text.GetComponentInParent<Selectable>() is { } button && button != null &&
                    !Inside(ScreenRect(button), LayoutChecks.Screen)) continue;
                Expect(ink.width < 1 || !Overlap(rect, ink), $"{at}: {name} ({Describe(rect)}) covers the game's '{text.GetParsedText()}' ({Describe(ink)})");
            }
            CheckTexts(at, name, part);
        }
    }

    private static bool IsShown(TMP_Text text) =>
        text.isActiveAndEnabled && text.color.a > 0.05f && !string.IsNullOrWhiteSpace(text.text) &&
        text.GetComponentsInParent<CanvasGroup>().All(group => group.alpha > 0.05f);

    /// <summary>The texts in <paramref name="part"/>: whole, inside it, apart from each other and large enough to read</summary>
    protected void CheckTexts(string at, string name, RectTransform part, bool scrolls = false)
    {
        var box = scrolls ? ScreenRect(part) : DrawnRect(part);
        var texts = part.GetComponentsInChildren<TMP_Text>().Where(IsShown).ToList();
        Expect(texts.Count > 0, $"{at}: {name} shows no text");
        var inks = new List<(string Text, Rect Ink)>();
        foreach (var text in texts)
        {
            var ink = InkRect(text);
            if (ink.width < 1) continue;
            var shown = text.GetParsedText();
            if (shown.Length > 40) shown = shown[..40] + "...";
            Expect(!text.isTextTruncated && !text.isTextOverflowing, $"{at}: '{shown}' in {name} is cut off");
            Expect(scrolls ? InsideHorizontally(ink, box) : Inside(ink, box), $"{at}: '{shown}' ({Describe(ink)}) sticks out of {name} ({Describe(box)})");

            // The size of the letters on the screen: the font's, scaled as the text is
            var corner = ScreenRect(text.rectTransform);
            var size = text.fontSize * corner.height / Math.Max(text.rectTransform.rect.height, 1) / UnityEngine.Screen.height;
            if (size < smallest.Size) smallest = (size, $"'{shown}' in {name}, {at}");
            Expect(size >= SmallestText, $"{at}: '{shown}' in {name} is too small to read: {size * 1080:0.0} pixels on a 1080 screen");
            foreach (var (other, otherInk) in inks)
                Expect(!Overlap(ink, otherInk), $"{at}: '{shown}' ({Describe(ink)}) runs into '{other}' ({Describe(otherInk)}) in {name}");
            inks.Add((shown, ink));
        }
    }
}

/// <summary>
/// While playing: the line-up of ten bosses, the ranked times, the DPS line, folded and open, and the banner of a boss that
/// arrives, with bosses that have more bars than one under their health, and the countdown to the next boss
/// </summary>
[FullSuiteOnly("a game on every screen format")]
public class GameHudScreensTest : ScreenSizeTestBase
{
    protected override IEnumerator Run()
    {
        var (lineup, pace) = (BossHud.LineupShown, PaceHud.Shown);
        RankedHud.ShowRankedStatsOverride = true;
        PaceHud.ShowBossDpsOverride = true;
        try
        {
            BossHud.LineupShown = true;
            var options = new BossOptions
            {
                Tiers = 10, SpawnRounds = "40,50,60,70,80,90,100,110,120,130",
                TierBosses = "Bloonarius,BlastapopoulosElite,Diamondback,Lych,Vortex,Dreadbloon,Phayze,LychElite,VortexElite,BloonariusElite"
            };
            // A lot of health, so its numbers are as wide as they get
            yield return StartCustomGame(options, Challenge(39, 100).Build());
            yield return AtEachSize(Countdown);

            var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
            foreach (var tier in new[] {1, 2, 3})
            {
                PaceHud.Shown = false;
                manager.SpawnBoss(tier, false);
                yield return WaitFor(() => PaceHud.Panel != null, $"The DPS of tier {tier}", 15);
                yield return AtEachSize(size => Playing(size, tier));
                manager.CurrentBoss?.Destroy();
                CustomBossState.OnBossDefeated(tier);
                yield return WaitFor(() => PaceHud.Panel == null, $"Tier {tier} gone", 10);
            }
            yield return ToMainMenu();
            AssertNoProblems();
        }
        finally
        {
            BossHud.LineupShown = lineup;
            PaceHud.Shown = pace;
            PaceHud.ShowBossDpsOverride = null;
            RankedHud.ShowRankedStatsOverride = null;
        }
    }

    private static Transform Hud => RankedHud.Panel!.transform.root;

    private IEnumerator Countdown(string size)
    {
        BossHud.Update(true);
        RankedHud.Update(true);
        var ui = AssertNotNull(Object.FindObjectOfType<BossUI>(), $"{size}: no boss panel")!;
        var parts = new List<(string, RectTransform)>
        {
            ("the line-up", BossHud.Lineup!.RectTransform), ("the ranked times", RankedHud.Panel!.RectTransform)
        };
        CheckParts($"{size}, before a boss", parts, Hud);
        CheckTexts($"{size}, before a boss", "the countdown", ui.bossArrivalTxt.rectTransform);
        yield return Picture("hud-countdown", size);

        BossHud.LineupShown = false;
        BossHud.Update(true);
        yield return null;
        CheckTexts($"{size}, before a boss", "the folded line-up", BossHud.Lineup!.RectTransform);
        yield return Picture("hud-folded", size);
        BossHud.LineupShown = true;
    }

    private IEnumerator Playing(string size, int tier)
    {
        foreach (var open in new[] {false, true})
        {
            PaceHud.Shown = open;
            PaceHud.Update(true);
            BossHud.Update(true);
            RankedHud.Update(true);
            yield return null;
            var at = $"{size}, tier {tier}, DPS {(open ? "open" : "folded")}";
            var parts = new List<(string, RectTransform)>
            {
                ("the line-up", BossHud.Lineup!.RectTransform), ("the ranked times", RankedHud.Panel!.RectTransform),
                ("the DPS", AssertNotNull(PaceHud.Panel, $"{at}: no DPS")!.RectTransform)
            };
            CheckParts(at, parts, Hud);
            if (!open) continue;
            yield return Picture($"hud-tier{tier}", size);
            if (tier != 2) continue;

            // The banner comes and goes by itself, over the map: it may cover no part of ours
            AccessTools.Method(typeof(BossHud), "OnSpawned").Invoke(null, [tier]);
            yield return new WaitForSecondsRealtime(0.6f);
            parts.Add(("the banner", AssertNotNull(BossHud.Banner, $"{at}: no banner")!.RectTransform));
            CheckParts($"{at}, with the banner", parts, Hud);
            yield return Picture("hud-banner", size);
        }
    }
}

/// <summary>
/// The victory and defeat screens: the statistics of one, five and ten tiers, the ranked box and the button that copies the
/// bosses Random picked
/// </summary>
[FullSuiteOnly("a won and a lost game on every screen format")]
public class EndScreensTest : ScreenSizeTestBase
{
    protected override IEnumerator Run()
    {
        RankedHud.ShowRankedStatsOverride = true;
        try
        {
            yield return Start(new BossOptions {Tiers = 1, SpawnRounds = "40", TierBosses = "Random"}, "Vortex");
            ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
            var bridge = InGame.instance.bridge;
            bridge.SetFastForward(true);
            yield return WaitFor(() =>
            {
                NoAutoPlay();
                if (!bridge.AreRoundsActive() && !bridge.Simulation.gameWon) bridge.StartRound();
                return bridge.Simulation.gameWon;
            }, "Victory", 90);
            BossVictoryScreen? victory = null;
            yield return WaitFor(() => (victory = Object.FindObjectOfType<BossVictoryScreen>()) != null, "The victory screen", 30);
            // Its card turns and moves into place first
            yield return new WaitForSecondsRealtime(4);
            yield return AtEachSize(size => Screens(size, "victory", victory!));
            yield return ToMainMenu();

            yield return Start(new BossOptions {Tiers = 2, SpawnRounds = "40,60", TierBosses = "Random,Random"}, "Vortex,Phayze");
            var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
            InGame.instance.bridge.StartRound();
            yield return WaitFor(() => manager.CurrentBoss != null, "The boss", 15);
            var boss = manager.CurrentBoss!;
            boss.SetPath(boss.path, boss.path.Length - 1, true);
            BossDefeatScreen? defeat = null;
            yield return WaitFor(() => (defeat = Object.FindObjectOfType<BossDefeatScreen>()) != null, "The defeat screen", 45);
            yield return new WaitForSecondsRealtime(2);
            yield return AtEachSize(size => Screens(size, "defeat", defeat!));
            yield return ToMainMenu();
            AssertNoProblems();
        }
        finally
        {
            RankedHud.ShowRankedStatsOverride = null;
            LastGame.Clear();
        }
    }

    /// <summary>
    /// A game as the Boss Creator starts one with Random tiers, so the end screens can copy its bosses. The picks are always
    /// the same: Diamondback with little health and the strong tower can hang the game (<see cref="BossModTest.PlaceStrongTower"/>).
    /// </summary>
    private IEnumerator Start(BossOptions setup, string picks)
    {
        var dcm = Challenge(40, 0.1f).Build();
        var options = (setup with {TierBosses = picks, RandomTiers = string.Join(",", Enumerable.Range(1, setup.Tiers))}).Sanitized();
        yield return StartCustomGame(options, dcm);
        LastGame.Remember(setup, CustomBossState.ActiveOptions!, dcm);
    }

    private IEnumerator Screens(string size, string which, Component screen)
    {
        var run = CustomBossRun.Stats;
        foreach (var tiers in new[] {1, 5, 10})
        {
            // The last one not beaten on the defeat screen, with the widest rounds and lives there are
            CustomBossRun.Set(run with
            {
                Retries = 12, Seconds = 7384,
                Tiers = Enumerable.Range(1, tiers).Select(tier => which == "defeat" && tier == tiers
                    ? new TierRun(tier, 100 + tier * 10)
                    : new TierRun(tier, 100 + tier * 10, 109 + tier * 10, 123456)).ToArray()
            });
            var parts = new List<(string, RectTransform)>
            {
                ("the statistics", AssertNotNull(RunStatsPanel.Show(screen), $"{size}: no statistics on the {which} screen")!.RectTransform),
                ("the copy button", AssertNotNull(LineupButton.Show(screen), $"{size}: no copy button on the {which} screen")!.RectTransform)
            };
            if (screen.TryCast<BossVictoryScreen>() is { } victory)
            {
                RankedHud.ShowSummary(victory);
                parts.Add(("the ranked box", AssertNotNull(RankedHud.Summary, $"{size}: no ranked box")!.RectTransform));
            }
            yield return new WaitForSecondsRealtime(0.3f);
            CheckParts($"{size}, {which}, {tiers} tiers", parts, screen.transform, "InGame/");
            yield return Picture($"{which}-{tiers}", size);
        }
        CustomBossRun.Set(run);
    }
}

/// <summary>
/// What opens over the Boss Creator: Past Events, the longest of the explanations behind an i, a boss's own, the question
/// before a setup is loaded, and What's New with more than fits
/// </summary>
[FullSuiteOnly("every window on every screen format")]
public class PopupScreensTest : ScreenSizeTestBase
{
    protected override IEnumerator Run()
    {
        yield return ToMainMenu();
        ClickBossCreator();
        yield return WaitForBossCreator();
        yield return AtEachSize(Windows);
        yield return ToMainMenu();
        AssertNoProblems();
    }

    private IEnumerator Windows(string size)
    {
        var section = BossEditorSection.Current!;
        section.OpenPastEvents();
        yield return new WaitForSecondsRealtime(0.75f);
        var events = AssertNotNull(PastEventsBrowser.Current, $"{size}: Past Events did not open")!;
        PastEvents(size, events);
        yield return Picture("past-events", size);
        events.Hide();

        var longest = typeof(Texts).GetFields().Where(field => field.Name.EndsWith("Info", StringComparison.Ordinal))
            .Select(field => field.GetValue(null)).OfType<string>().OrderByDescending(key => key.T().Length).First();
        EditorRows.ShowInfo(Texts.BossTiers, longest);
        yield return OnePopup(size, "the longest explanation");
        EditorRows.ShowBossInfo(Il2CppAssets.Scripts.Data.Boss.BossType.Blastapopoulos);
        yield return OnePopup(size, "a boss's explanation");

        var sentence = string.Join(' ', Enumerable.Repeat("The Boss Creator shows something new.", 8));
        Assert(WhatsNew.Show(WhatsNew.Body(Enumerable.Range(1, 8).Select(i => (new ChangelogEntry(WhatsNew.Current, "", []),
            new ChangelogPoint($"A long title for point number {i} of the list", "", sentence))).ToList())), $"{size}: What's New did not show");
        yield return OnePopup(size, "What's New");
    }

    private void PastEvents(string size, PastEventsBrowser events)
    {
        Canvas.ForceUpdateCanvases();
        var panel = ScreenRect(events.Panel.RectTransform);
        Expect(Inside(panel, LayoutChecks.Screen), $"{size}: Past Events ({Describe(panel)}) is not on the screen");
        CheckTexts(size, "Past Events", events.Panel.RectTransform, scrolls: true);
        var controls = new[] {events.Search.transform, events.BossFilter.transform, events.YearFilter.transform, events.ModeFilter.transform, events.Close.transform}
            .Select(control => (control.name, Rect: ScreenRect(control.GetComponent<RectTransform>()))).ToList();
        for (var i = 0; i < controls.Count; i++)
        {
            Expect(Inside(controls[i].Rect, panel) || controls[i].name == events.Close.name && Inside(controls[i].Rect, LayoutChecks.Screen),
                $"{size}: {controls[i].name} ({Describe(controls[i].Rect)}) is outside Past Events ({Describe(panel)})");
            foreach (var other in controls.Skip(i + 1))
                Expect(!Overlap(controls[i].Rect, other.Rect), $"{size}: {controls[i].name} covers {other.name} in Past Events");
        }
    }

    private IEnumerator OnePopup(string size, string what)
    {
        Popup? popup = null;
        yield return WaitForPopup(found => popup = found);
        // Its opening animation done, and What's New's list made
        yield return new WaitForSecondsRealtime(1);
        Canvas.ForceUpdateCanvases();
        var scroll = WhatsNew.ScrollOf(popup!);
        var body = ScreenRect(scroll != null ? scroll.GetComponent<RectTransform>() : popup!.body.rectTransform);
        Expect(Inside(body, LayoutChecks.Screen), $"{size}: the text of {what} ({Describe(body)}) is not on the screen");
        if (scroll == null) CheckTexts(size, what, popup!.body.rectTransform);
        foreach (var button in popup!.GetComponentsInChildren<Button>())
        {
            var rect = ScreenRect(button);
            if (!button.isActiveAndEnabled || rect.width * rect.height > UnityEngine.Screen.width * UnityEngine.Screen.height / 4f) continue;
            Expect(Inside(rect, LayoutChecks.Screen), $"{size}: {button.name} of {what} ({Describe(rect)}) is not on the screen");
            var text = scroll != null ? body : InkRect(popup.body);
            Expect(!Overlap(rect, text), $"{size}: {button.name} ({Describe(rect)}) covers the text of {what} ({Describe(text)})");
        }
        yield return Picture(what.Replace("'", "").Replace(' ', '-'), size);
        yield return ClosePopup(popup!, true);
        yield return WaitFor(() => PopupScreen.instance.GetFirstActivePopup() == null, $"Closing {what}");
    }
}
