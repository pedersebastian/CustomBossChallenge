using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.UI.Menus;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Visuals;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;
using Il2CppTMPro;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>What the tests of the run statistics (#72) and the boss's pace (#86) share</summary>
public abstract class RunTestBase : ContinueTestBase
{
    /// <summary>On the screen, and over none of its controls</summary>
    /// <param name="behind">What lies behind the screen it is on and can't be clicked, by the start of its name</param>
    protected void AssertClear(RectTransform ours, string what, string? behind = null)
    {
        var rect = LayoutChecks.ScreenRect(ours);
        Assert(LayoutChecks.Inside(rect, LayoutChecks.Screen), $"{what} is off screen: {LayoutChecks.Describe(rect)}");
        foreach (var (name, other) in LayoutChecks.OtherControls(ours))
        {
            if (behind != null && name.StartsWith(behind, StringComparison.Ordinal)) continue;
            if (LayoutChecks.Overlap(rect, other)) Fail($"{what} covers {name}: {LayoutChecks.Describe(rect)} / {LayoutChecks.Describe(other)}");
        }
    }

    protected static IEnumerator Picture(string name)
    {
        if (ScreenshotTour.Folder is { Length: > 0 } folder) yield return ScreenshotTour.Capture(folder, name);
    }
}

/// <summary>
/// The boss's damage per second and time left (#86): folded away until it is opened, right for a boss that loses health at a
/// known pace, unmoved by healing, and gone with the boss
/// </summary>
public class PaceHudTest : RunTestBase
{
    protected override IEnumerator Run()
    {
        var shown = PaceHud.Shown;
        yield return CheckSetting();
        PaceHud.ShowBossDpsOverride = true;
        try
        {
            PaceHud.Shown = false;
            yield return StartCustomGame(new BossOptions {Tiers = 2, SpawnRounds = "40,60"}, Challenge(39).Build());
            PaceHud.Update(true);
            Assert(PaceHud.Panel == null, "No pace without a boss");

            var sim = InGame.instance.bridge.Simulation;
            var manager = sim.map.spawner.bossBloonManager;
            manager.SpawnBoss(1, false);
            yield return WaitFor(() => PaceHud.Panel != null, "The pace with the boss", 15);
            AssertEquals(string.Join("|", ShownTexts()), ScreenText.Plain($"{Menus.Texts.BossDps.T()} {Menus.TierStrip.LowerMark}"), "Folded away");
            AssertClear(PaceHud.Panel!.RectTransform, "The folded pace");
            yield return Picture("pace-folded");

            PaceHud.Panel.Button.onClick.Invoke();
            Assert(PaceHud.Shown, "A click opens it, and that is remembered");
            PaceHud.Update(true);
            AssertEquals(PaceHud.Now.DamagePerSecond, null, "No pace before the first hit");
            AssertEquals(ShownTexts().Count(text => text == "-"), 2, "Nothing to tell yet");
            AssertClear(PaceHud.Panel.RectTransform, "The pace");

            // Turned off with a boss alive it is gone at once, and turned on again it is as it was left
            PaceHud.ShowBossDpsOverride = false;
            PaceHud.Update(true);
            yield return null;
            Assert(PaceHud.Panel == null && GameObject.Find(PaceHud.PanelName) == null, "Nothing of it is left with Show Boss DPS off");
            yield return new WaitForSecondsRealtime(1);
            Assert(PaceHud.Panel == null, "It stays away with Show Boss DPS off");
            PaceHud.ShowBossDpsOverride = true;
            yield return WaitFor(() => PaceHud.Panel != null, "The pace back with Show Boss DPS on", 5);
            AssertClear(PaceHud.Panel!.RectTransform, "The pace, turned on again");
            Assert(PaceHud.Shown && ShownTexts().Contains(ScreenText.Plain(Menus.Texts.BossTimeLeft.T())), $"Open, as it was left: {string.Join(" | ", ShownTexts())}");

            // Under what another mod has put there; what only flies by is let be
            var place = PaceHud.Panel.transform.position;
            var other = Object.Instantiate(PaceHud.Panel.gameObject, PaceHud.Panel.transform.parent);
            other.name = "AnotherMod";
            var height = LayoutChecks.ScreenRect(PaceHud.Panel.RectTransform).height;
            for (var i = 0; i < 4; i++)
            {
                other.transform.position = place + new Vector3(0, i % 2 == 0 ? 1 : -1, 0) * (PaceHud.Panel.RectTransform.sizeDelta.y * PaceHud.Panel.transform.lossyScale.y * 0.5f);
                PaceHud.Update(true);
                AssertEquals(PaceHud.Panel.transform.position, place, "Something that moves doesn't move it");
            }

            PaceHud.Update(true);
            AssertClear(PaceHud.Panel.RectTransform, "The pace with something of another mod's there");
            var (its, ours) = (LayoutChecks.ScreenRect(other.GetComponent<RectTransform>()), LayoutChecks.ScreenRect(PaceHud.Panel.RectTransform));
            Assert(!LayoutChecks.Overlap(its, ours) && Math.Abs(its.yMin - ours.yMax) < height, $"Right under it: {LayoutChecks.Describe(its)} / {LayoutChecks.Describe(ours)}");
            yield return Picture("pace-under-other");
            other.name = BossHud.BannerName;
            PaceHud.Update(true);
            AssertEquals(PaceHud.Panel.transform.position, place, "CBC's own message, which is soon gone, doesn't move it");
            Object.DestroyImmediate(other);
            PaceHud.Update(true);
            AssertEquals(PaceHud.Panel.transform.position, place, "Back when it is gone");

            // Two a frame of the game, at any speed the game runs at
            var boss = manager.CurrentBoss!;
            const double perFrame = 2;
            yield return Lose(boss, perFrame, 300);
            var (damage, left) = PaceHud.Now;
            Assert(damage is > 110 and < 130, $"120 a second is shown as {damage}");
            var expected = boss.health / 120.0;
            Assert(left is { } time && Math.Abs(time.TotalSeconds / expected - 1) < 0.1, $"{boss.health} health at 120 a second lasts {left}, not {expected:0}s");
            PaceHud.Update(true);
            var texts = ShownTexts();
            Assert(texts.Contains(ShownNumber.Short(PaceHud.Now.DamagePerSecond!.Value)), $"The pace is written: {string.Join(" | ", texts)}");
            Assert(texts.Contains(RunStats.PlayTime(PaceHud.Now.TimeLeft!.Value.TotalSeconds)), $"The time left is written: {string.Join(" | ", texts)}");
            yield return Picture("pace");

            // A boss that heals isn't losing less than nothing
            boss.health += 100;
            yield return Lose(boss, perFrame, 60);
            Assert(PaceHud.Now.DamagePerSecond is > 110 and < 130, $"After healing: {PaceHud.Now.DamagePerSecond}");

            boss.Destroy();
            yield return WaitFor(() => PaceHud.Panel == null, "The pace gone with the boss", 5);
            AssertEquals(PaceHud.Now.DamagePerSecond, null, "And forgotten");
            yield return ToMainMenu();
        }
        finally
        {
            PaceHud.Shown = shown;
            PaceHud.ShowBossDpsOverride = null;
        }
    }

    /// <summary>Show Boss DPS is on by default, and Mod Settings shows it and its group in the player's language</summary>
    private IEnumerator CheckSetting()
    {
        AssertEquals(Settings.ShowBossDps.GetDefaultValue(), true, "Show Boss DPS is on by default");
        ModSettingsMenu.Open(ModContent.GetInstance<CustomBossChallenge>());
        yield return new WaitForSecondsRealtime(3);
        yield return Picture("pace-setting");
        var texts = Object.FindObjectsOfType<TMP_Text>().Where(text => text.isActiveAndEnabled).Select(text => text.Shown()).ToList();
        foreach (var key in new[] {Settings.BossFightName + " Category", "ShowBossDps Setting Name"})
        {
            var expected = ScreenText.Plain((Menus.Texts.KeyPrefix + key).T());
            Assert(texts.Contains(expected), $"Mod Settings must show '{expected}'");
        }
        yield return ToMainMenu();
    }

    private static IEnumerator Lose(Bloon boss, double perFrame, int frames)
    {
        var time = InGame.instance.bridge.Simulation.time;
        var (start, last) = (time.elapsed, time.elapsed);
        while (last < start + frames)
        {
            yield return null;
            boss.health -= (int) ((time.elapsed - last) * perFrame);
            last = time.elapsed;
            PaceHud.Update(true);
        }
    }

    private static List<string> ShownTexts() => PaceHud.Panel!.GetComponentsInChildren<TMP_Text>()
        .Where(text => text.isActiveAndEnabled).Select(text => text.Shown()).ToList();
}

/// <summary>
/// The statistics of a run (#72): the tiers' rounds and lives, taken back by a retry and kept by Continue with the retries
/// and the time, and shown on the victory screen next to the ranked times, and on the defeat screen
/// </summary>
[FullSuiteOnly("plays a game to victory and one to defeat")]
public class RunStatsTest : RunTestBase
{
    private static RunStats Stats => CustomBossRun.Stats;
    private static string Tiers => string.Join(" ", Stats.Tiers.Select(run => $"{run.Tier}:{RunStats.Rounds(run)}/{run.Lives}"));

    private IEnumerator PlayUntil(Func<bool> done, string what)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        yield return WaitFor(() =>
        {
            NoAutoPlay();
            if (!done() && !bridge.AreRoundsActive() && !bridge.Simulation.gameWon && !bridge.Simulation.GameOver) bridge.StartRound();
            return done();
        }, what, 120);
    }

    protected override IEnumerator Run()
    {
        RankedHud.ShowRankedStatsOverride = true;
        yield return StartCustomGame(new BossOptions {Tiers = 2, SpawnRounds = "40,42"}, Challenge(39, 0.1f).Build());
        AssertEquals(Tiers, "", "Nothing yet");
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        yield return PlayUntil(() => InGame.instance.bridge.GetCurrentRound() + 1 >= 42 && !InGame.instance.bridge.AreRoundsActive(), "Rounds 39 to 41");
        var first = Stats.Tiers.Single();
        AssertEquals((first.Tier, first.Arrived), (1, 40), "Tier 1 arrived");
        Assert(first.Beaten is 40 or 41 && first.Lives is > 0 and <= 5000, $"And was beaten: {Tiers}");
        var saved = Tiers;
        var seconds = Stats.Seconds;
        Assert(seconds > 0.5, $"Time was played: {seconds}");

        InGame.instance.bridge.StartRound();
        yield return WaitFor(() => Stats.Tiers.Count == 2, "Tier 2 arriving", 60);
        AssertEquals(Stats.Tiers[1].Arrived, 42, "Tier 2's round");
        CustomBossRetries.RetryFrom(42, true);
        yield return WaitForLoadedGame();
        AssertEquals((Tiers, Stats.Retries), (saved, 1), "After a retry");
        Assert(Stats.Seconds >= seconds, "The time played goes on");

        // Closed in the middle of a round: the time played since the last one ended counts too
        yield return new WaitForSecondsRealtime(2);
        seconds = Stats.Seconds;
        yield return CloseGame();
        ClickBossCreator();
        Popup? popup = null;
        yield return WaitForPopup(found => popup = found);
        yield return ClosePopup(popup!, true);
        yield return WaitForLoadedGame();
        AssertEquals((Tiers, Stats.Retries), (saved, 1), "In a continued game");
        Assert(Stats.Seconds >= seconds, "With its time");

        // A saved tower comes back as the game makes it, without the strength the test gave its model
        foreach (var tower in InGame.instance.GetTowers().ToArray()) tower.Destroy();
        yield return new WaitForSecondsRealtime(0.5f);
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        yield return PlayUntil(() => InGame.instance.bridge.Simulation.gameWon, "Victory");
        AssertEquals(Stats.Tiers.Count, 2, "Two tiers");
        Assert(Stats.Tiers.All(run => run.Beaten != null), $"Both beaten: {Tiers}");
        BossVictoryScreen? victory = null;
        yield return WaitFor(() => (victory = Object.FindObjectOfType<BossVictoryScreen>()) != null, "The victory screen", 30);
        yield return new WaitForSecondsRealtime(4);
        var ended = Stats.Seconds;
        AssertPanel(victory!, 2);
        var panel = victory!.transform.Find(RunStatsPanel.Name).GetComponent<RectTransform>();
        var ranked = AssertNotNull(RankedHud.Summary, "The ranked times")!;
        Assert(!LayoutChecks.Overlap(LayoutChecks.ScreenRect(panel), LayoutChecks.ScreenRect(ranked.RectTransform)), "Next to the ranked times, not over them");
        yield return Picture("stats-victory");
        yield return OtherSizes(victory!, "stats-victory");
        AssertEquals(Stats.Seconds, ended, "The time stops when the game is won");
        yield return ToMainMenu();

        // Lost to tier 1, with no tower; a new game starts with nothing of the last one
        yield return StartCustomGame(new BossOptions {Tiers = 3, SpawnRounds = "40,41,43"}, Challenge(40).Build());
        AssertEquals((Tiers, Stats.Retries), ("", 0), "A new game starts over");
        yield return PlayUntil(() => InGame.instance.bridge.Simulation.GameOver, "Defeat");
        BossDefeatScreen? defeat = null;
        yield return WaitFor(() => (defeat = Object.FindObjectOfType<BossDefeatScreen>()) != null, "The defeat screen", 30);
        yield return new WaitForSecondsRealtime(3);
        AssertEquals(Tiers, "1:40-/", "Tier 1 arrived and wasn't beaten");
        AssertPanel(defeat!, 1);
        yield return Picture("stats-defeat");
        yield return OtherSizes(defeat!, "stats-defeat");
        yield return ToMainMenu();

        // Lost to a boss that got through: the game takes it away as it does a beaten one, but it wasn't beaten
        yield return StartCustomGame(new BossOptions {Tiers = 3, SpawnRounds = "40,60,80"}, Challenge(40).Build());
        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        InGame.instance.bridge.StartRound();
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss that gets through", 15);
        var boss = manager.CurrentBoss!;
        boss.SetPath(boss.path, boss.path.Length - 1, true);
        yield return WaitFor(() => InGame.instance.bridge.Simulation.GameOver, "Defeat by a boss that got through", 30);
        defeat = null;
        yield return WaitFor(() => (defeat = Object.FindObjectOfType<BossDefeatScreen>()) != null, "The defeat screen", 30);
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(Tiers, "1:40-/", "A boss that got through wasn't beaten");
        AssertPanel(defeat!, 1);
        yield return ToMainMenu();
    }

    /// <summary>
    /// With pictures only, as it needs a window: the sizes of <c>CBC_RESOLUTIONS</c>, with the run's tiers and with ten
    /// </summary>
    private IEnumerator OtherSizes(Component screen, string name)
    {
        var sizes = ScreenshotTour.Folder is {Length: > 0} ? ScreenshotTour.Resolutions : [];
        if (sizes.Length == 0) yield break;
        var (width, height, mode, run) = (Screen.width, Screen.height, Screen.fullScreenMode, Stats);
        foreach (var (w, h) in sizes)
        {
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (var tiers in new[] {run.Tiers, Enumerable.Range(1, 10).Select(tier => new TierRun(tier, tier * 20, tier * 20 + 15, 123456)).ToArray()})
            {
                CustomBossRun.Set(run with {Tiers = tiers});
                RunStatsPanel.Show(screen);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Picture($"{name}-{w}x{h}-{tiers.Count}");
                AssertPanel(screen, tiers.Count);
            }
        }
        CustomBossRun.Set(run);
        Screen.SetResolution(width, height, mode);
        yield return new WaitForSecondsRealtime(1.5f);
        RunStatsPanel.Show(screen);
        yield return null;
    }

    private void AssertPanel(Component screen, int tiers)
    {
        var panel = AssertNotNull(screen.transform.Find(RunStatsPanel.Name), $"No statistics on {screen.name}")!;
        var texts = panel.GetComponentsInChildren<TMP_Text>().Select(text => text.Shown()).ToList();
        var expected = RunStatsPanel.Table().SelectMany(row => row).Where(cell => cell != "").Prepend(Texts.StatsTitle.T())
            .Concat(RunStatsPanel.Footer().SelectMany(line => new[] {line.Label, line.Value})).Select(ScreenText.Plain).ToList();
        AssertEquals(string.Join(" | ", texts), string.Join(" | ", expected), $"Statistics on {screen.name}");
        AssertEquals(RunStatsPanel.Table().Count, tiers + 1, "A row per tier under the header");
        Log($"{screen.name}: {string.Join(" | ", texts)}");
        AssertClear(panel.GetComponent<RectTransform>(), $"The statistics on {screen.name}", "InGame/");
        var rect = LayoutChecks.ScreenRect(panel.GetComponent<RectTransform>());
        foreach (var text in screen.GetComponentsInChildren<TMP_Text>())
        {
            if (!text.isActiveAndEnabled || text.transform.IsChildOf(panel) || string.IsNullOrWhiteSpace(text.text)) continue;
            if (LayoutChecks.Overlap(rect, LayoutChecks.LettersRect(text))) Fail($"The statistics cover '{text.text}' on {screen.name}");
        }
    }
}
