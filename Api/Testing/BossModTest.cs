using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api.Testing;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Models.Towers.Filters;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using Il2CppAssets.Scripts.Unity.UI_New.Main;
using CustomBossChallenge.Tests;
using UnityEngine;

namespace CustomBossChallenge.Api.Testing;

/// <summary>
/// The base class for the in-game tests of a mod that adds a boss (#375), and for Custom Boss Challenge's own: logs each
/// step so a hanging test is easy to spot in the log, starts every test from the main menu, gives it stores of its own so it
/// never touches the player's files, plays at the tests' fast forward, and makes sure exceptions thrown anywhere inside
/// nested coroutines fail the test. Which tests a run plays is <c>CBC_SUITE</c> and <c>CBC_TESTS</c> (<see cref="TestSuite"/>);
/// without them nothing runs, as Mod Helper only starts tests when it is asked to. docs/boss-api.md says how to run a boss
/// mod's tests.
/// </summary>
public abstract partial class BossModTest : ModTest
{
    internal const float MenuTimeout = 60;

    public sealed override IEnumerator Test()
    {
        TestRunReport.Watch(GetType().Assembly);

        // CBC_SUITE=quick leaves out the slow tests, CBC_TESTS=RetryTest,ContinueTest picks tests; the tests left out
        // pass right away (TestSuite)
        if (TestSuite.SkipReason(GetType()) is { } reason)
        {
            TestRunReport.Skip(Name, reason);
            yield break;
        }

        // Tests play custom games and use the Boss Creator, which must never touch the player's own files: their
        // unfinished game, last setup or saved setups (#110). Every test gets temporary stores of its own, and the
        // popup about newer files is left to the tests that look for it.
        var store = CustomBossRetries.Store;
        var lastSetup = Creator.BossMode.Store;
        var savedSetups = Creator.BossMode.Saved;
        var recentSetups = Creator.BossMode.Recent;
        var toldAboutNewerFiles = Creator.BossMode.ToldAboutNewerFiles;
        var whatsNew = Menus.WhatsNew.Store;
        TempFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CustomBossChallengeTest-" + Guid.NewGuid().ToString("N"));
        CustomBossRetries.Store = new Persistence.ContinueStore(System.IO.Path.Combine(TempFolder, "Continue.json"));
        Creator.BossMode.Store = new Persistence.LastSetupStore(System.IO.Path.Combine(TempFolder, "LastSetup.json"));
        Creator.BossMode.Saved = new Persistence.SavedSetupsStore(System.IO.Path.Combine(TempFolder, "SavedSetups.json"));
        Creator.BossMode.Recent = new Persistence.RecentSetupsStore(System.IO.Path.Combine(TempFolder, "RecentSetups.json"));
        Creator.BossMode.ToldAboutNewerFiles = true;
        Menus.WhatsNew.Store = new Persistence.WhatsNewStore(System.IO.Path.Combine(TempFolder, "WhatsNew.json"));
        Menus.WhatsNew.Suppressed = true;
        Menus.WhatsNew.EnabledOverride = null;
        CustomBossRetries.FailNextSnapshot = false;
        // A boss API test that failed halfway never put these back (its finally doesn't run), and every test after it would see them
        Api.BossHooks.Override = null;
        Api.BossHooks.ForgetNextTicks();
        System.Environment.SetEnvironmentVariable(BossApiTest.SwitchVariable, null);
        CustomBossChallenge.FailNextUpdate = null;
        Contained.FailPart = null;
        Visuals.RankedHud.ShowRankedStatsOverride = null;
        HookTrace.Reset();

        TestWatchdog.Start(Name);

        // Fast forward plays faster in tests than for players, so games that are played through take less time
        TestSpeed.Start(TestSuite.FastForward);

        // The time each test takes is logged, to see which tests make the suite slow
        Log("starting");
        var started = UnityEngine.Time.realtimeSinceStartup;
        // The test is stepped here rather than handed to Mod Helper, so a failure still puts everything back below (#421):
        // Mod Helper drops a coroutine that throws, and the stores, the language and the speed would stay as the test left
        // them for every test after it
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
        var steps = RunSafely(Steps());
        while (true)
        {
            try
            {
                if (!steps.MoveNext()) break;
            }
            catch (Exception e)
            {
                failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
                break;
            }
            TestWatchdog.Beat();
            yield return steps.Current;
        }

        if (failure != null)
        {
            // Best effort, so the next test starts clean: popups the test left open, then back to the main menu and the
            // player's language. What fails here is logged; the test fails with its own failure.
            var cleanup = RunSafely(AfterFailure());
            while (true)
            {
                try
                {
                    if (!cleanup.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Log($"couldn't put everything back after the failure: {e.Message}");
                    break;
                }
                TestWatchdog.Beat();
                yield return cleanup.Current;
            }
        }
        else
        {
            Log($"done in {UnityEngine.Time.realtimeSinceStartup - started:0}s");
        }

        TestSpeed.Stop();
        TestWatchdog.Stop();
        Visuals.RankedHud.ShowRankedStatsOverride = null;
        CustomBossRetries.Store = store;
        Creator.BossMode.Store = lastSetup;
        Creator.BossMode.Saved = savedSetups;
        Creator.BossMode.Recent = recentSetups;
        Creator.BossMode.ToldAboutNewerFiles = toldAboutNewerFiles;
        Menus.WhatsNew.Store = whatsNew;
        Menus.WhatsNew.Suppressed = false;
        Menus.WhatsNew.EnabledOverride = null;
        try
        {
            if (System.IO.Directory.Exists(TempFolder)) System.IO.Directory.Delete(TempFolder, true);
        }
        catch (Exception e)
        {
            Log($"couldn't delete {TempFolder}: {e.Message}");
        }

        failure?.Throw();
    }

    /// <summary>The test between its setup and its cleanup</summary>
    private IEnumerator Steps()
    {
        // A popup an earlier test left open would be found by this test's WaitForPopup (#421)
        yield return CancelPopups();
        yield return ToMainMenu();
        // CBC_LANGUAGE=Arabic runs the test in that language: tests must pass in any language (TestLanguage)
        yield return TestLanguage.Switch();
        // The player's own map saves (their unfinished games) must come out of every test as they went in
        var savedMaps = RetryTest.SavedMaps(true);
        yield return Run();
        if (!ExpectsHookFailures && HookTrace.FailureLines() is {Count: > 0} failures)
        {
            Fail("A hook of a boss threw, which CBC logs and carries on from: " + string.Join("; ", failures) +
                 ". A test that throws on purpose says so with ExpectsHookFailures.");
        }
        yield return SavedMapsUnchanged(savedMaps);
        if (TestLanguage.Switched)
        {
            yield return ToMainMenu();
            yield return TestLanguage.Restore();
        }
    }

    /// <summary>What a failed test leaves is put away: popups, the match, the test's language (#421)</summary>
    private IEnumerator AfterFailure()
    {
        yield return CancelPopups();
        yield return ToMainMenu();
        yield return CancelPopups();
        if (TestLanguage.Switched) yield return TestLanguage.Restore();
    }

    /// <summary>
    /// Closes the popups that are open as the player's Esc does, with their cancel (#421). A popup a test opened and left is
    /// otherwise still there in the next test, and <see cref="WaitForPopup"/> would find it.
    /// </summary>
    protected static IEnumerator CancelPopups()
    {
        for (var i = 0; i < 5 && Il2CppAssets.Scripts.Unity.UI_New.Popups.PopupScreen.instance?.GetFirstActivePopup() is { } popup; i++)
        {
            ModHelper.Msg<CustomBossChallenge>($"closing a popup left open: {popup.name}");
            popup.CancelClicked();
            yield return new WaitForSecondsRealtime(0.7f);
        }
    }

    /// <summary>
    /// A folder of this test's own, deleted when it is done; <see cref="CustomBossRetries.Store"/>,
    /// <see cref="Creator.BossMode.Store"/> and <see cref="Creator.BossMode.Saved"/> write into it
    /// </summary>
    protected string TempFolder { get; private set; } = "";

    protected abstract IEnumerator Run();

    /// <summary>
    /// Whether the test makes a boss's hooks throw on purpose. CBC catches what a hook throws and logs it, so a boss that
    /// threw in every call would otherwise pass a test that only asks whether its hooks were called: a test fails when any
    /// hook of any boss threw, unless it says here that this is what it tests.
    /// </summary>
    protected virtual bool ExpectsHookFailures => false;

    /// <summary>
    /// Starts the custom boss game <paramref name="setup"/> describes, on the Tutorial map unless it says another, and waits for it to load: what the Boss
    /// Creator's Play does, with the model the Boss Challenge screen makes. <paramref name="change"/> changes that model
    /// first, for what the setup doesn't have. Like Play, it refuses a setup with a problem
    /// (<see cref="SetupProblemOf"/>): the test fails with it, unless <see cref="BossTestSetup.IgnoreProblem"/> is set.
    /// </summary>
    protected IEnumerator StartBossGame(BossTestSetup setup, Action<Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel>? change = null)
    {
        if (!setup.IgnoreProblem && SetupProblemOf(setup) is { } problem) Fail($"Play would refuse the setup: {problem}");

        var dcm = TestUtils.BaseDcm();
        if (setup.Mode is { } mode) dcm.mode = mode;
        if (setup.FirstRound is { } round) dcm.startRules.round = round;
        if (setup.Lives is { } lives) dcm.startRules.lives = dcm.startRules.maxLives = lives;
        if (setup.Map is { } map) dcm.map = map;
        if (setup.Cash is { } cash) dcm.startRules.cash = cash;
        if (setup.BossHealth is { } health) dcm.bloonModifiers.healthMultipliers.boss = health;
        if (setup.BossSpeed is { } speed) dcm.bloonModifiers.bossSpeedMultiplier = speed;
        change?.Invoke(dcm);
        yield return LoadIntoGame(Creator.BossGameLauncher.BuildInGameData(dcm, setup.Options));
    }

    /// <summary>
    /// What stops the setup from being played, as the player would be told, or null: a boss that isn't available, or what a
    /// boss's <see cref="ModCustomBoss.SetupProblem"/> says. The same check as the Boss Creator's Play.
    /// </summary>
    protected static string? SetupProblemOf(BossTestSetup setup) => BossApi.ProblemOf(setup.Options, setup.Mode);

    /// <summary>
    /// Opens the Boss Creator as the player does, with a setup of the test's own (the stores are in <see cref="TempFolder"/>),
    /// and waits for it. <see cref="CreatorShowsBoss"/> and <see cref="PickBossInCreator"/> then ask about a boss. Since CBC 2.18.0.
    /// </summary>
    protected IEnumerator OpenBossCreator()
    {
        Creator.BossMode.Enter();
        yield return WaitFor(() => UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.ChallengeEditor.ChallengeEditor>() != null &&
                                   Menus.BossEditorSection.Current != null, "Opening the Boss Creator", 30);
        yield return new WaitForSecondsRealtime(1);
    }

    /// <summary>Whether the open Boss Creator has a button for the boss that is on screen. Since CBC 2.18.0.</summary>
    protected static bool CreatorShowsBoss(ModCustomBoss boss) =>
        Menus.BossEditorSection.Current?.BossButtons.TryGetValue(boss.Boss, out var button) == true && button.gameObject.activeInHierarchy;

    /// <summary>Clicks the boss's button in the open Boss Creator and says whether the setup then has the boss. Since CBC 2.18.0.</summary>
    protected static bool PickBossInCreator(ModCustomBoss boss)
    {
        if (Menus.BossEditorSection.Current?.BossButtons.TryGetValue(boss.Boss, out var button) != true) return false;
        button.Button.onClick.Invoke();
        return Creator.BossMode.Options.Boss == boss.Boss;
    }

    /// <summary>The match's boss tier on the map, or null between tiers and outside a match</summary>
    protected static Il2CppAssets.Scripts.Simulation.Bloons.Bloon? BossOnMap =>
        InGame.instance?.bridge?.Simulation?.map?.spawner?.bossBloonManager?.CurrentBoss;

    /// <summary>The tier of <see cref="BossOnMap"/>, or 0</summary>
    protected static int TierOnMap =>
        BossOnMap != null ? InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.CurrentBossTier : 0;

    /// <summary>Starts the next round, unless one is on already</summary>
    protected static void StartRound()
    {
        var bridge = InGame.instance.bridge;
        if (!bridge.AreRoundsActive()) bridge.StartRound();
    }

    /// <summary>
    /// Plays rounds at fast forward until <paramref name="tier"/> of the boss is on the map. Start the game near its round to
    /// keep the test short, with lives to spare: <c>new BossTestSetup(boss.Boss) {SpawnRounds = [40], FirstRound = 39,
    /// Lives = 5000}</c>.
    /// </summary>
    protected IEnumerator WaitForTier(int tier, float seconds = 90)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        // A tier that came and was beaten while a frame went by arrived too (#421)
        while (TierOnMap < tier && CustomBossState.HighestDefeatedTier < tier)
        {
            if (bridge.Simulation.GameOver)
            {
                Fail($"The game was lost before tier {tier} arrived: the lives ran out (give the setup more Lives, or place a tower)");
            }
            if (Time.realtimeSinceStartup - start > seconds)
            {
                Fail($"Tier {tier} didn't arrive in {seconds}s: tier {TierOnMap} is on the map, round {bridge.GetCurrentRound() + 1}");
            }
            StartRound();
            yield return null;
        }
    }

    /// <summary>
    /// Places a dart monkey that pops everything (<see cref="PlaceStrongTower"/>) and plays at fast forward until the game
    /// is won. The test fails when it is lost or takes longer than <paramref name="seconds"/>.
    /// </summary>
    protected IEnumerator PlayToVictory(float seconds = 300)
    {
        var bridge = InGame.instance.bridge;
        PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.gameWon)
        {
            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > seconds) Fail($"No victory after {seconds}s, on tier {TierOnMap}");
            StartRound();
            yield return null;
        }
        Log($"won on round {bridge.GetCurrentRound() + 1}");
    }

    /// <summary>
    /// What <see cref="ModCustomBoss.SaveState"/> gave for the last round CBC saved, as it is in the file a retry or a
    /// continued game reads, or null when that round has none. The test fails when no round is saved at all, so a test that
    /// expects null checks something (#421): wait for <see cref="HasSavedGame"/> first when the first save is still to come.
    /// </summary>
    protected static string? SavedBossState(ModCustomBoss boss)
    {
        var game = CustomBossRetries.Store.TryLoad();
        if (game == null) throw new AssertException("CBC has no round saved yet: play a round of a custom game first, or wait for HasSavedGame");
        return game!.Latest.Snapshot.BossStates?.GetValueOrDefault(boss.BossName);
    }

    /// <summary>
    /// A failure thrown where <see cref="ModTest.Fail"/> can't be called, in a static helper: <see cref="RunSafely"/> fails the
    /// test with its message, as it does with Mod Helper's own of the same name
    /// </summary>
    private sealed class AssertException(string message) : Exception(message);

    /// <summary>Whether CBC has saved a round of this test's game, which <see cref="SavedBossState"/> reads</summary>
    protected static bool HasSavedGame => CustomBossRetries.Store.TryLoad() != null;

    /// <summary>
    /// Loses the match (<see cref="LoseAndOpenDefeatScreen"/>) and clicks Retry Last Round on the defeat screen, then waits
    /// for the round to be played again: the boss gets <see cref="BossMatchContext.ResumedState"/> back in
    /// <see cref="ModCustomBoss.OnMatchStart"/>. <paramref name="onDefeatScreen"/> runs before the click, when
    /// <see cref="SavedBossState"/> is what the retry gives back: rounds go on after the retry and save again.
    /// </summary>
    protected IEnumerator RetryLastRound(Action? onDefeatScreen = null)
    {
        InGame.instance.SetHealth(1);
        Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen? screen = null;
        yield return LoseAndOpenDefeatScreen(found => screen = found);
        onDefeatScreen?.Invoke();
        screen!.retryButton.onClick.Invoke();
        yield return WaitForPlaying("The match after Retry Last Round", 30);
    }

    /// <summary>
    /// Goes to the main menu and continues the custom game CBC saved, as the Boss Creator's Continue does: the boss gets the
    /// last saved round's <see cref="BossMatchContext.ResumedState"/> back
    /// </summary>
    protected IEnumerator ContinueSavedGame()
    {
        yield return ToMainMenu();
        var game = CustomBossRetries.Store.TryLoad();
        if (game == null) Fail("CBC has no game saved to continue: play a round of a custom game first");
        CustomBossState.Clear();
        Creator.BossGameLauncher.Continue(game!);
        yield return WaitForPlaying("The continued game", 60);
    }

    private IEnumerator WaitForPlaying(string what, float seconds)
    {
        // The old match is still there for a moment after the click
        yield return new WaitForSecondsRealtime(1);
        yield return WaitFor(() => InGame.instance?.bridge?.Simulation is {GameOver: false} &&
                                   UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen>() == null,
            what, seconds);
        yield return new WaitForSecondsRealtime(1);
    }

    /// <summary>
    /// How many times CBC called the hook of the boss in this test, e.g. <c>HookCalls(boss, nameof(boss.OnSpawn))</c>. Every
    /// hook and presentation call counts, the per-frame ones too. Set <c>CBC_TRACE_HOOKS=1</c> to have the log say when each
    /// is first called in a match.
    /// </summary>
    protected static int HookCalls(ModCustomBoss boss, string hook) => HookTrace.CountOf(boss.BossName, hook);

    /// <summary>
    /// How many of those calls threw, e.g. <c>HookErrors(boss, nameof(boss.OnSkull))</c>. A call that threw is in
    /// <see cref="HookCalls"/> too, as CBC counts it before it makes it. A test fails by itself when any hook threw (see
    /// <see cref="ExpectsHookFailures"/>), so this is for a test that wants to say which.
    /// </summary>
    protected static int HookErrors(ModCustomBoss boss, string hook) => HookTrace.FailuresOf(boss.BossName, hook);

    /// <summary>
    /// Saves a picture of the screen as <c>&lt;name&gt;.png</c> in the folder <c>CBC_SCREENSHOTS</c> names, and does nothing
    /// without it. Headless runs (no window) can't take pictures: run the game windowed to have them.
    /// </summary>
    protected static IEnumerator Screenshot(string name)
    {
        if (!TakesScreenshots) yield break;
        yield return ScreenshotTour.Capture(System.Environment.GetEnvironmentVariable(ScreenshotTour.EnvironmentVariable)!, name);
    }

    /// <summary>Whether <see cref="Screenshot"/> takes pictures in this run: for a test that waits for a better moment only then</summary>
    protected static bool TakesScreenshots =>
        !string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable(ScreenshotTour.EnvironmentVariable));

    private IEnumerator SavedMapsUnchanged(string before)
    {
        var after = RetryTest.SavedMaps(true);
        if (after != before)
        {
            var was = before.Split(", ", StringSplitOptions.RemoveEmptyEntries);
            var now = after.Split(", ", StringSplitOptions.RemoveEmptyEntries);
            Fail($"The test changed the player's map saves: added {string.Join(", ", now.Except(was))}, " +
                 $"removed {string.Join(", ", was.Except(now))}");
        }
        yield break;
    }

    protected void Log(string message)
    {
        ModHelper.Msg<CustomBossChallenge>($"{Name}: {message}");
        TestWatchdog.Beat($"{Name}: {message}");
    }

    /// <summary>
    /// How long loading a game may take. Mod Helper allows 10 seconds, which the 14th 10-tier game of TierLookTest
    /// went over late in a full run, when loading has become slower after many games (#231, #235).
    /// </summary>
    internal const float LoadTimeout = 60;

    private static readonly System.Reflection.MethodInfo SetupBridge =
        HarmonyLib.AccessTools.Method(typeof(ModTest), "SetupBridge") ??
        throw new MissingMethodException(nameof(ModTest), "SetupBridge");

    /// <summary>
    /// Mod Helper's <see cref="ModTest.LoadIntoGame"/>, with <see cref="LoadTimeout"/> instead of its 10 seconds
    /// </summary>
    protected new IEnumerator LoadIntoGame(InGameData inGameData)
    {
        InGameData._editableInstance = inGameData;
        var data = InGameData.Editable;
        if (string.IsNullOrEmpty(data.selectedMap)) data.selectedMap = DefaultMap;
        if (string.IsNullOrEmpty(data.selectedDifficulty)) data.selectedDifficulty = DefaultDifficulty;
        if (string.IsNullOrEmpty(data.selectedMode)) data.selectedMode = DefaultMode;

        var start = Time.realtimeSinceStartup;
        yield return Timeout(Il2CppAssets.Scripts.Unity.UI_New.UI.instance.LoadGameEnumerator(null, null, null, false, false, false),
            LoadTimeout);
        Log($"game loaded in {Time.realtimeSinceStartup - start:0.0}s");
        SetupBridge.Invoke(null, [InGame.instance?.bridge]);
    }

    /// <summary>
    /// The test passes without checking what it normally checks, so the run doesn't count for a release
    /// (<see cref="TestRunReport"/>)
    /// </summary>
    protected void Skip(string reason)
    {
        Log($"skipped: {reason}");
        TestRunReport.Skip(Name, reason);
    }

    /// <summary>
    /// Steps through a coroutine and all managed coroutines it yields, turning any exception into a test failure.
    /// Without this, exceptions in nested coroutines are only logged and the test still counts as succeeded.
    /// </summary>
    private IEnumerator RunSafely(IEnumerator coroutine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(coroutine);

        while (stack.Count > 0)
        {
            var current = stack.Peek();
            bool moved;
            Exception? error = null;
            try
            {
                moved = current.MoveNext();
            }
            catch (Exception e)
            {
                moved = false;
                error = e;
            }

            if (error != null)
            {
                Fail(error.GetType().Name == "AssertException" ? error.Message : error.ToString());
            }

            if (!moved)
            {
                stack.Pop();
            }
            else if (current.Current is IEnumerator nested)
            {
                stack.Push(nested);
            }
            else
            {
                yield return current.Current;
            }
        }
    }

    private static bool OnMainMenu =>
        InGame.instance == null && MenuManager.instance != null &&
        MenuManager.instance.GetCurrentMenu()?.Is<MainMenu>() == true;

    protected IEnumerator WaitForPopup(Action<Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup> found)
    {
        Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup? popup = null;
        yield return WaitFor(() => (popup = Il2CppAssets.Scripts.Unity.UI_New.Popups.PopupScreen.instance.GetFirstActivePopup()) != null,
            "Showing a popup");
        found(popup!);
    }

    protected static IEnumerator ClosePopup(Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup popup, bool ok)
    {
        if (ok) popup.OKClicked();
        else popup.CancelClicked();
        yield return new WaitForSecondsRealtime(1);
    }

    protected IEnumerator WaitFor(Func<bool> condition, string what, float seconds = 20)
    {
        var start = Time.realtimeSinceStartup;
        while (!condition())
        {
            if (Time.realtimeSinceStartup - start > seconds) Fail($"{what} took more than {seconds}s");
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    /// <summary>
    /// <see cref="WaitFor"/>, looking every frame: for a test that times what it waits for, as in the tests' fast forward a
    /// quarter second is 150 simulation frames
    /// </summary>
    protected IEnumerator WaitForEachFrame(Func<bool> condition, string what, float seconds = 20)
    {
        var start = Time.realtimeSinceStartup;
        while (!condition())
        {
            if (Time.realtimeSinceStartup - start > seconds) Fail($"{what} took more than {seconds}s");
            yield return null;
        }
    }

    /// <summary>
    /// Goes to the main menu. Mod Helper's EnsureOnMainMenuWithNoPopUps can wait forever when it is called again
    /// right after reaching the main menu, so it is only used when actually needed.
    /// </summary>
    protected IEnumerator ToMainMenu()
    {
        yield return GetToMainMenu();

        // Menus ignore requests to open while another menu is still opening or closing
        var start = Time.realtimeSinceStartup;
        while (MenuManager.instance != null &&
               (MenuManager.instance.IsClosingOrOpeningMenu || MenuManager.instance.IsTransitioning))
        {
            // A menu still moving after this long is stuck, and the next step would be ignored (#421)
            if (Time.realtimeSinceStartup - start > 10) Fail("The main menu was still opening after 10s");
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    private IEnumerator GetToMainMenu()
    {
        if (OnMainMenu) yield break;

        yield return new WaitForSecondsRealtime(1);
        if (OnMainMenu) yield break;

        // Outside of a game, backing out of menus is more reliable than Mod Helper's helper
        for (var i = 0; i < 5 && InGame.instance == null && MenuManager.instance != null &&
                        MenuManager.instance.GetCurrentMenu() != null && !OnMainMenu; i++)
        {
            MenuManager.instance.Back();
            yield return new WaitForSecondsRealtime(1.5f);
        }
        if (OnMainMenu) yield break;

        // Out of a game, the game's own way. Since BTD6 58.0, Mod Helper's helper calling GoToMainMenu while the
        // victory or defeat screen is still the current menu stops the main menu from loading (#342).
        if (InGame.instance != null)
        {
            InGame.instance.ReturnToMainMenu().StartCoroutine();
            var start = Time.realtimeSinceStartup;
            while (!OnMainMenu && Time.realtimeSinceStartup - start < MenuTimeout) yield return null;
            if (OnMainMenu)
            {
                Log("on main menu");
                yield break;
            }
        }

        yield return Timeout(EnsureOnMainMenuWithNoPopUps(), MenuTimeout);
        Log("on main menu");
    }

    /// <summary>How long <see cref="LoseAndOpenDefeatScreen"/> gives a game to end</summary>
    internal const float DefeatTimeoutSeconds = 240;

    /// <summary>
    /// Plays rounds until the game is lost, then waits for the defeat screen
    /// </summary>
    protected IEnumerator LoseAndOpenDefeatScreen(Action<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen> found)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.GameOver)
        {
            if (Time.realtimeSinceStartup - start > DefeatTimeoutSeconds) Fail("The game didn't end");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            yield return new WaitForSecondsRealtime(0.25f);
        }
        Log($"lost on round {bridge.GetCurrentRound() + 1}");

        Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen? screen;
        start = Time.realtimeSinceStartup;
        while ((screen = UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen>()) == null)
        {
            if (Time.realtimeSinceStartup - start > 30) Fail("The defeat screen did not open");
            yield return new WaitForSecondsRealtime(0.25f);
        }
        yield return new WaitForSecondsRealtime(1);
        found(screen);
    }

    /// <summary>
    /// Makes the match's dart monkey pop everything on screen, including bosses, and places one at the map's centre. It is only
    /// placed, not checked: wait for a tower with a range of 2000 before relying on it. The game hangs on some maps with it
    /// (Ravine with a boss of much health, Diamondback at a low Boss Health floods the map); the watchdog (<c>CBC_WATCHDOG_SECONDS</c>)
    /// ends such a run instead of letting it wait for good (#482)
    /// </summary>
    protected internal static void PlaceStrongTower(TowerModel towerModel)
    {
        MakeStrong(towerModel);
        CreateTowerAt(InGame.instance.bridge, Vector2.zero, towerModel, costOverride: 0);
    }

    /// <summary>
    /// Changes the match's tower model so its towers pop everything on screen, including bosses
    /// </summary>
    protected internal static void MakeStrong(TowerModel towerModel)
    {
        foreach (var attack in towerModel.GetAttackModels())
        {
            attack.range = 2000;
            foreach (var weapon in attack.weapons)
            {
                weapon.rate = 0.02f;
                weapon.projectile.pierce = 100000;
                var damage = weapon.projectile.GetDamageModel();
                if (damage == null) continue;
                damage.damage = 1000000;
                damage.immuneBloonProperties = Il2Cpp.BloonProperties.None;
            }
        }

        towerModel.range = 2000;
        towerModel.GetDescendants<FilterInvisibleModel>().ForEach(filter => filter.isActive = false);
    }

    /// <summary>
    /// How long CBC's calls into the boss have taken since the game started, its tick and its look together, in
    /// <see cref="System.Diagnostics.Stopwatch"/> ticks: two readings some frames apart tell what the boss costs a frame
    /// </summary>
    protected static long FrameTicks(ModCustomBoss boss)
    {
        var name = Config.BossList.Name(boss.Boss);
        return Ticks("Boss " + name) + Ticks("Look " + name);
    }

    private static long Ticks(string part) => CustomBossChallenge.UpdateTicks.TryGetValue(part, out var ticks) ? ticks : 0;
}
