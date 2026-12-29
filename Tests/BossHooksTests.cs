using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Hooks for the tests of the boss hooks (#370): they count what they are called with, and throw where they are told to.
/// <see cref="BossHooks.Override"/> gives them to the test boss, so a real boss's game runs through them without a second
/// boss on the list.
/// </summary>
internal sealed class CountingHooks : IBossHooks
{
    public readonly List<string> Calls = [];
    public readonly List<int> SpawnTiers = [];
    public readonly List<string> SpawnIds = [];
    public readonly List<string> SpawnBossTypes = [];
    public readonly List<BossType> SpawnBossData = [];
    public bool BossPanelShown = true;
    public readonly List<int> DefeatedTiers = [];
    public readonly List<int> LeakedTiers = [];
    public int Ticks;

    /// <summary>What a test looks at while OnTierDefeated or OnLeak runs</summary>
    public Action<BossTierContext>? Gone;
    public readonly List<bool> SpawnElite = [];
    public bool TickElite;
    public int TicksWithBoss;
    public float MostHealthLost;

    /// <summary>What the last tick said, with the boss on the map or not</summary>
    public float DistanceToExit = -1;
    public long LastFrame = -1;
    public bool FramesGoUp = true;
    public bool OwnBossWasCurrent = true;
    public int MatchStarts;
    public int MatchEnds;
    public int OwnedLeaks;
    public bool HandleOwnedLeaks;

    /// <summary>Whether every tick, tier and owned leak context had the match's setup, which uses the boss</summary>
    public bool SetupEverywhere = true;

    private void SawSetup(BossSetup? setup, BossType boss) => SetupEverywhere &= setup != null && setup.Uses(boss);
    public HashSet<string> Throwing { get; } = [];
    public HashSet<string> Owns { get; } = [];

    /// <summary>What SaveState gives, followed by a number that goes up; null saves nothing</summary>
    public string? State;
    private int saves;
    public readonly List<string?> ResumedStates = [];

    /// <summary>The models ChangeMatchModel was given, and what it saw of the setup and of CBC's own changes</summary>
    public readonly List<IntPtr> ChangedModels = [];
    public bool SetupUsesBoss = true;
    public readonly List<int> FirstSpawnRounds = [];
    public const int RangeBonus = 10;

    public IReadOnlyCollection<string> OwnedBloonIds => Owns;

    public void ChangeMatchModel(BossModelContext context)
    {
        ChangedModels.Add(context.GameModel.Pointer);
        SetupUsesBoss &= context.Setup.Uses(context.Boss);
        FirstSpawnRounds.Add(context.GameModel.bossSpawnRounds[0]);
        context.GameModel.GetTowerFromId("DartMonkey").range += RangeBonus;
        Enter(nameof(ChangeMatchModel));
    }

    private void Enter(string hook)
    {
        Calls.Add(hook);
        if (Throwing.Contains(hook)) throw new InvalidOperationException($"{hook} throws");
    }

    public void OnMatchStart(BossMatchContext context)
    {
        MatchStarts++;
        ResumedStates.Add(context.ResumedState);
        Enter(nameof(OnMatchStart));
    }

    public void OnMatchEnd(BossMatchContext context)
    {
        MatchEnds++;
        Enter(nameof(OnMatchEnd));
    }

    public string? SaveState(BossMatchContext context)
    {
        Enter(nameof(SaveState));
        return State == null ? null : $"{State} {++saves}";
    }

    public void OnTick(BossTickContext context)
    {
        Ticks++;
        DistanceToExit = context.DistanceToExit;
        SawSetup(context.Setup, context.Boss);
        if (context.OwnBoss != null)
        {
            TicksWithBoss++;
            TickElite = context.Elite;
            MostHealthLost = Math.Max(MostHealthLost, context.HealthLost);
            OwnBossWasCurrent &= context.CurrentBoss != null && context.CurrentBoss.Pointer == context.OwnBoss.Pointer && context.Tier > 0;
        }

        if (context.Frame < LastFrame) FramesGoUp = false;
        LastFrame = context.Frame;
        if (Throwing.Contains(nameof(OnTick))) throw new InvalidOperationException("OnTick throws");
    }

    public void OnSpawn(BossTierContext context)
    {
        SpawnTiers.Add(context.Tier);
        SawSetup(context.Setup, context.Boss);
        SpawnElite.Add(context.Elite);
        SpawnIds.Add(context.Bloon.bloonModel.id);
        SpawnBossTypes.Add(InGame.instance.bridge.Simulation.model.bossBloonType);
        SpawnBossData.Add(InGameData.CurrentGame.bossData.bossBloon);
        BossPanelShown &= UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.InGame.Races.BossUI>() != null;
        Enter(nameof(OnSpawn));
    }

    public void OnTierDefeated(BossTierContext context)
    {
        DefeatedTiers.Add(context.Tier);
        Gone?.Invoke(context);
        SawSetup(context.Setup, context.Boss);
        Enter(nameof(OnTierDefeated));
    }

    public void OnLeak(BossTierContext context)
    {
        LeakedTiers.Add(context.Tier);
        Gone?.Invoke(context);
        Enter(nameof(OnLeak));
    }

    public bool OnOwnedBloonLeaked(OwnedBloonContext context)
    {
        OwnedLeaks++;
        SawSetup(context.Setup, context.Boss);
        Enter(nameof(OnOwnedBloonLeaked));
        return HandleOwnedLeaks;
    }
}

/// <summary>Base of the tests of the hooks: the test boss's hooks are the test's counting ones until it is over</summary>
public abstract class BossHooksTest : BossApiTest
{
    // Its hooks throw where the test says so
    protected override bool ExpectsHookFailures => true;

    internal CountingHooks Hooks { get; } = new();

    protected sealed override IEnumerator RunOn()
    {
        var boss = TestBoss;
        BossHooks.Override = asked => asked == boss ? Hooks : null;
        BossHooks.ForgetTold();
        try
        {
            yield return RunWithHooks();
        }
        finally
        {
            BossHooks.Override = null;
        }
    }

    protected abstract IEnumerator RunWithHooks();

    protected static Il2CppAssets.Scripts.Models.ServerEvents.DailyChallengeModel WeakDcm()
    {
        var dcm = BaseDcm();
        dcm.startRules.round = 39;
        dcm.startRules.lives = dcm.startRules.maxLives = 5000;
        dcm.bloonModifiers.healthMultipliers.boss = 0.05f;
        dcm.disableMK = true;
        return dcm;
    }

    /// <summary>Plays with a strong tower until the game is won</summary>
    protected IEnumerator PlayToVictory(int tiers)
    {
        var bridge = InGame.instance.bridge;
        ExtraTierGameTest.PlaceStrongTower(InGame.instance.GetGameModel().GetTowerFromId("DartMonkey"));
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.gameWon)
        {
            if (bridge.Simulation.GameOver) Fail($"Lost on round {bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > 300) Fail("No victory after 300s");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            yield return null;
        }

        AssertEquals(CustomBossState.HighestDefeatedTier, tiers, "Every tier was defeated");
    }
}

/// <summary>
/// A whole game with the test boss through its hooks: the match is started and ended once, every frame is ticked in order
/// with the boss's health, each tier spawns as the boss with the game's boss type and the host's boss data and is beaten,
/// and a bloon the boss owns that leaks is its to deal with. All but the owned bloon's hook throw every time they are
/// called: each is guarded, the game is still won, and each hook is logged once however often it threw.
/// </summary>
public class BossHooksGameTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = TestBoss, Tiers = 2, SpawnRounds = "40,42"};
        foreach (var hook in new[] {"ChangeMatchModel", "OnMatchStart", "OnMatchEnd", "OnSpawn", "OnTierDefeated"}) Hooks.Throwing.Add(hook);
        Hooks.Owns.Add("Moab");
        Hooks.HandleOwnedLeaks = true;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), options));
        AssertEquals(Hooks.MatchStarts, 1, "The match start came once");
        AssertEquals(BossHooks.ActiveBosses.Count, 1, "The test boss is the one boss in the match");

        // A bloon the boss owns leaks: it said it dealt with it, so no lives are lost
        InGame.instance.SpawnBloons("Moab", 1, 0);
        yield return WaitFor(() => InGame.instance.GetBloons().Any(bloon => bloon.bloonModel.id == "Moab"), "An owned bloon", 5);
        var lives = InGame.instance.GetHealth();
        InGame.instance.GetBloons().First(bloon => bloon.bloonModel.id == "Moab").Leaked();
        yield return null;
        AssertEquals(Hooks.OwnedLeaks, 1, "The boss was told its owned bloon leaked");
        AssertEquals(InGame.instance.GetHealth(), lives, "A leak the boss dealt with costs no lives, and the held up lives are put back");

        // And when it says it did not, the game takes its lives
        Hooks.HandleOwnedLeaks = false;
        InGame.instance.SpawnBloons("Moab", 1, 0);
        yield return WaitFor(() => InGame.instance.GetBloons().Any(bloon => bloon.bloonModel.id == "Moab"), "A second owned bloon", 5);
        lives = InGame.instance.GetHealth();
        InGame.instance.GetBloons().First(bloon => bloon.bloonModel.id == "Moab").Leaked();
        yield return null;
        AssertEquals(Hooks.OwnedLeaks, 2, "The boss was told again");
        // Leaked() on a bloon doesn't take lives when called by hand, so the lives themselves can't tell the two apart; what
        // can be seen is that the lives held up for the leak are put back, never left a billion too high
        AssertEquals(InGame.instance.GetHealth(), lives, "The lives are as they were after a leak the boss left alone");

        // One of the mod's own parts that fails in every step is logged once, and takes no hook with it
        CustomBossChallenge.FailedUpdates.Clear();
        Contained.FailPart = "glow of the screen";
        yield return PlayToVictory(2);
        Contained.FailPart = null;
        AssertEquals(string.Join(", ", CustomBossChallenge.FailedUpdates), "glow of the screen", "What failed");

        AssertEquals(string.Join(",", Hooks.SpawnTiers), "1,2", "Each tier spawned once, in order");
        AssertEquals(string.Join(",", Hooks.DefeatedTiers), "1,2", "Each tier was beaten once, in order");
        AssertEquals(string.Join(",", Hooks.SpawnIds), "TestBoss1,TestBoss2", "The boss of each tier");
        AssertEquals(string.Join(",", Hooks.SpawnBossTypes), "TestBoss,TestBoss", "The game's boss type is the boss's name");
        AssertEquals(string.Join(",", Hooks.SpawnBossData), "Bloonarius,Bloonarius", "The game's boss data is the host's");
        Assert(Hooks.BossPanelShown, "The game's boss panel was there");
        AssertEquals(Hooks.LeakedTiers.Count, 0, "Nothing leaked");
        Assert(Hooks.Ticks > 100, $"Every frame was ticked: {Hooks.Ticks}");
        Assert(Hooks.TicksWithBoss > 0, "The boss was on the map in some frames");
        Assert(Hooks.TicksWithBoss < Hooks.Ticks, "And the frames without it were ticked too");
        Assert(Hooks.FramesGoUp, "The frames never go back");
        Assert(Hooks.OwnBossWasCurrent, "OwnBoss is the current boss, with its tier");
        Assert(Hooks.MostHealthLost > 0, "A hit shows as health lost since the last frame");
        Assert(Hooks.SetupEverywhere, "Every tick, tier and owned leak was told the match's setup");
        AssertEquals(Hooks.MatchEnds, 0, "The match isn't over yet");

        yield return ToMainMenu();
        AssertEquals(Hooks.MatchEnds, 1, "Back at the main menu the match is over");
        AssertEquals(BossHooks.ActiveBosses.Count, 0, "No boss is in a match after it");
        Assert(CustomBossChallenge.UpdateTicks.ContainsKey("Boss TestBoss"), "The boss's frame time is counted");
        Assert(BossHooks.ToldKeys.Contains("TestBoss/OwnedBloonIds/Moab"), "A game bloon among the owned ids is warned about");
        var told = BossHooks.ToldKeys.Where(key => key.StartsWith("TestBoss/") && !key.Contains("OwnedBloonIds"))
            .OrderBy(key => key).ToArray();
        AssertEquals(string.Join(",", told), "TestBoss/ChangeMatchModel,TestBoss/OnMatchEnd,TestBoss/OnMatchStart,TestBoss/OnSpawn,TestBoss/OnTierDefeated",
            "Each hook that threw was logged, once");
        // The calls that threw are counted as calls and as errors, so a test can tell a hook that ran from one that threw
        Assert(HookTrace.CountOf("TestBoss", nameof(IBossHooks.OnSpawn)) > 0, "The calls are counted");
        AssertEquals(HookTrace.FailuresOf("TestBoss", nameof(IBossHooks.OnSpawn)), HookTrace.CountOf("TestBoss", nameof(IBossHooks.OnSpawn)),
            "Every call of a hook that throws every time is an error");
        Assert(HookTrace.FailureLines().Any(line => line.StartsWith("TestBoss/OnSpawn: ")), "The errors are listed with the first one");
    }
}

/// <summary>
/// A boss that leaves the map with health left has leaked: its OnLeak is called, not OnTierDefeated, and the tier isn't
/// beaten
/// </summary>
public class BossHooksLeakTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "40"};
        var dcm = WeakDcm();
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        var bridge = InGame.instance.bridge;
        var manager = bridge.Simulation.map.spawner.bossBloonManager;
        bridge.SetFastForward(true);
        bridge.StartRound();
        yield return WaitFor(() => manager.CurrentBoss != null, "The boss arriving", 90);
        // Crossing the whole map takes minutes: it leaks the way the game takes a boss off the map when it gets to the end
        manager.CurrentBoss!.Leaked();
        yield return WaitFor(() => Hooks.LeakedTiers.Count > 0, "The boss leaking", 20);
        AssertEquals(string.Join(",", Hooks.LeakedTiers), "1", "OnLeak came for tier 1");
        AssertEquals(Hooks.DefeatedTiers.Count, 0, "A leak is not a defeat");
        AssertEquals(CustomBossState.HighestDefeatedTier, 0, "The tier isn't beaten");
        Assert(!bridge.Simulation.gameWon, "A boss that leaked doesn't win the game");
        yield return ToMainMenu();
    }
}

/// <summary>
/// Two mod bosses in one match (#402). Both own "Moab": only the first of the boss list is asked before either has been on
/// the map, and then only the one there. The contexts say which boss is there and whether it is Elite. A per-frame hook that
/// keeps throwing is called 60 times and no more, until the next match.
/// </summary>
public class BossSeveralTest : BossApiTest
{
    protected override bool ExpectsHookFailures => true;

    private sealed class Frames : IBossPresentation
    {
        public int Calls;
        public int Tier;
        public bool Elite;
        public bool Throw;

        public bool OnUpdate(BossFrameContext context)
        {
            Calls++;
            (Tier, Elite) = (context.Tier, context.Elite);
            if (Throw) throw new InvalidOperationException("OnUpdate throws");
            return false;
        }
    }

    protected override IEnumerator RunOn()
    {
        var first = TestBoss;
        Assert(BossList.TryParse("TestBossFull", out var second), "The second test boss is registered");
        var order = BossList.All.Where(boss => boss == first || boss == second).ToArray();
        AssertEquals(order[0], first, "TestBoss comes first in the boss list");

        var hooks = new Dictionary<BossType, CountingHooks> {[first] = new(), [second] = new()};
        foreach (var counting in hooks.Values)
        {
            counting.Owns.Add("Moab");
            counting.HandleOwnedLeaks = true;
        }

        var frames = new Frames();
        BossHooks.Override = asked => hooks.GetValueOrDefault(asked);
        BossLooks.Override = asked => asked == second ? frames : null;
        BossHooks.ForgetTold();
        try
        {
            var options = new BossOptions {Boss = first, Tiers = 2, SpawnRounds = "40,60", TierBosses = "TestBossFullElite,TestBoss"}
                .Sanitized();
            var dcm = BaseDcm();
            dcm.startRules.round = 39;
            dcm.startRules.lives = dcm.startRules.maxLives = 5000;
            dcm.disableMK = true;
            yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
            Assert(BossHooks.ToldKeys.Contains("TestBossFull/OwnedBloonIds/Moab/TestBoss"), "The shared id is warned about");

            yield return LeakMoab();
            AssertEquals((hooks[first].OwnedLeaks, hooks[second].OwnedLeaks), (1, 0), "Before either arrives, the first is asked");

            var bridge = InGame.instance.bridge;
            var manager = bridge.Simulation.map.spawner.bossBloonManager;
            bridge.StartRound();
            yield return WaitFor(() => manager.CurrentBoss != null && hooks[second].TicksWithBoss > 0, "The second boss arriving", 90);
            yield return new WaitForSecondsRealtime(0.5f);
            AssertEquals(string.Join(",", hooks[second].SpawnElite), "True", "Its tier spawned as Elite");
            Assert(hooks[second].TickElite, "And is Elite in its ticks");
            AssertEquals((frames.Tier, frames.Elite), (1, true), "The frame context has it on the map");
            AssertEquals(hooks[first].TicksWithBoss, 0, "The other boss isn't on the map");

            yield return LeakMoab();
            AssertEquals((hooks[first].OwnedLeaks, hooks[second].OwnedLeaks), (1, 1), "Then the one on the map is asked, and only it");

            var ticks = hooks[second].Ticks;
            var calls = frames.Calls;
            hooks[second].Throwing.Add(nameof(IBossHooks.OnTick));
            frames.Throw = true;
            yield return new WaitForSecondsRealtime(5);
            AssertEquals(hooks[second].Ticks - ticks, HookFailures.Limit, "OnTick stops after that many failures in a row");
            AssertEquals(frames.Calls - calls, HookFailures.Limit, "So does OnUpdate");
            Assert(BossHooks.ToldKeys.Contains("TestBossFull/OnTick/stopped"), "And the log says so");
            var others = hooks[first].Ticks;
            yield return new WaitForSecondsRealtime(1);
            Assert(hooks[first].Ticks > others, "The other boss is still ticked");

            hooks[second].Throwing.Clear();
            ticks = hooks[second].Ticks;
            InGame.instance.RunRestart();
            yield return WaitFor(() => hooks[second].Ticks > ticks, "The next match calling it again", 30);
            yield return ToMainMenu();
            AssertEquals(frames.Tier, 0, "No tier after the match");
        }
        finally
        {
            BossHooks.Override = null;
            BossLooks.Override = null;
        }
    }

    private IEnumerator LeakMoab()
    {
        InGame.instance.SpawnBloons("Moab", 1, 0);
        yield return WaitFor(() => InGame.instance.GetBloons().Any(bloon => bloon.bloonModel.id == "Moab"), "A Moab", 5);
        InGame.instance.GetBloons().First(bloon => bloon.bloonModel.id == "Moab").Leaked();
        yield return null;
    }
}

/// <summary>
/// A boss changes the model of a match it is in (#401): after CBC's own changes, once for each model, so the change is
/// there once after a restart, a retry and in a continued game. The game's own model never gets it, and neither does the
/// next match, which doesn't have the boss.
/// </summary>
public class BossModelHookTest : BossHooksTest
{
    private static float DartRange(Il2CppAssets.Scripts.Models.GameModel model) => model.GetTowerFromId("DartMonkey").range;

    private float gameRange;

    private void ChangedOnce(string when)
    {
        Log($"{when}: {Hooks.ChangedModels.Count} model(s) changed");
        AssertEquals(DartRange(InGame.instance.GetGameModel()), gameRange + CountingHooks.RangeBonus, $"{when}: the change is there once");
        AssertEquals(Hooks.ChangedModels.Distinct().Count(), Hooks.ChangedModels.Count, $"{when}: no model was changed twice");
        AssertEquals(DartRange(Game.instance.model), gameRange, $"{when}: the game's own model is as it was");
    }

    protected override IEnumerator RunWithHooks()
    {
        gameRange = DartRange(Game.instance.model);
        var options = new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "41"};
        var dcm = WeakDcm();
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        dcm.startRules.lives = dcm.startRules.maxLives = 1;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        AssertEquals(Hooks.ChangedModels.Count, 1, "A new game's model is changed once");
        Assert(Hooks.SetupUsesBoss, "The setup it is given uses the boss");
        AssertEquals(Hooks.FirstSpawnRounds[0], options.GameSpawnRounds[0], "CBC's own changes were made already");
        Assert(Hooks.Calls.IndexOf("ChangeMatchModel") < Hooks.Calls.IndexOf("OnMatchStart"), "Before the match starts");
        ChangedOnce("New game");

        BossDefeatScreen? screen = null;
        yield return LoseAndOpenDefeatScreen(found => screen = found);
        screen!.retryButton.onClick.Invoke();
        yield return WaitForResume();
        ChangedOnce("Retry Last Round");

        var starts = Hooks.MatchStarts;
        InGame.instance.RunRestart();
        yield return WaitFor(() => Hooks.MatchStarts > starts, "A restart", 30);
        yield return new WaitForSecondsRealtime(2);
        ChangedOnce("Restart");

        yield return LoseAndOpenDefeatScreen(found => screen = found);
        var game = AssertNotNull(CustomBossRetries.Store.TryLoad(), "The lost game")!;
        yield return ToMainMenu();
        CustomBossState.Clear();
        starts = Hooks.MatchStarts;
        var changes = Hooks.ChangedModels.Count;
        BossGameLauncher.Continue(game);
        yield return WaitFor(() => Hooks.MatchStarts > starts && InGame.instance?.bridge?.Simulation != null, "The continued game", 60);
        yield return new WaitForSecondsRealtime(2);
        Assert(Hooks.ChangedModels.Count > changes, "A continued game has a model of its own, which is changed");
        ChangedOnce("Continue");

        yield return ToMainMenu();
        changes = Hooks.ChangedModels.Count;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), new BossOptions {Boss = BossType.Bloonarius, Tiers = 1}));
        AssertEquals(Hooks.ChangedModels.Count, changes, "A match without the boss doesn't call it");
        AssertEquals(DartRange(InGame.instance.GetGameModel()), gameRange, "And has nothing of the last match's change");
        yield return ToMainMenu();

        // The setup's boss with every tier another boss plays no tier, so it isn't in the match (#423)
        var replaced = new BossOptions {Boss = TestBoss, Tiers = 2, SpawnRounds = "41,42", TierBosses = "Bloonarius,Lych"}.Sanitized();
        Assert(!replaced.Uses(TestBoss), "A setup whose tiers all have other bosses doesn't use its own");
        Assert(new BossOptions {Boss = TestBoss, Tiers = 2, TierBosses = "Bloonarius,Random"}.Sanitized().Uses(TestBoss),
            "A Random tier may draw the setup's boss");
        starts = Hooks.MatchStarts;
        changes = Hooks.ChangedModels.Count;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(WeakDcm(), replaced));
        AssertEquals(Hooks.ChangedModels.Count, changes, "Its model hook isn't called");
        AssertEquals(Hooks.MatchStarts, starts, "Nor its match start");
        AssertEquals(BossHooks.ActiveBosses.Count, 0, "No mod boss is in the match");
        yield return ToMainMenu();
    }
}

/// <summary>
/// What a boss saves with a round comes back after a free retry and in a continued game, and not after a restart. One
/// that is too long, or a SaveState that throws, saves nothing and stops nothing.
/// </summary>
public class BossStateTest : BossHooksTest
{
    protected override IEnumerator RunWithHooks()
    {
        var options = new BossOptions {Boss = TestBoss, Tiers = 1, SpawnRounds = "40"};
        var dcm = WeakDcm();
        dcm.bloonModifiers.healthMultipliers.boss = 1;
        dcm.startRules.lives = dcm.startRules.maxLives = 1;
        Hooks.State = "state";
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));
        AssertEquals(Hooks.ResumedStates.Last(), null, "Nothing to resume in a new game");

        BossDefeatScreen? screen = null;
        yield return LoseAndOpenDefeatScreen(found => screen = found);
        var kept = AssertNotNull(CustomBossRetries.Store.TryLoad(), "The lost game")!;
        var saved = AssertNotNull(kept.Latest.Snapshot.BossStates?.GetValueOrDefault(TestBossName), "The state in the file")!;

        screen!.retryButton.onClick.Invoke();
        yield return WaitForResume();
        AssertEquals(Hooks.ResumedStates.Last(), saved, "Retry Last Round gives the state of the round back");

        InGame.instance.RunRestart();
        yield return WaitFor(() => Hooks.ResumedStates.Last() == null, "A restart with nothing to resume", 30);
        yield return new WaitForSecondsRealtime(2);
        AssertEquals(Hooks.ResumedStates.Last(), null, "A restart gives nothing back");

        yield return LoseAndOpenDefeatScreen(found => screen = found);
        var game = AssertNotNull(CustomBossRetries.Store.TryLoad(), "The game lost again")!;
        var kept2 = AssertNotNull(game.Latest.Snapshot.BossStates?.GetValueOrDefault(TestBossName), "The state in the file")!;
        yield return ToMainMenu();
        CustomBossState.Clear();
        var starts = Hooks.MatchStarts;
        BossGameLauncher.Continue(game);
        yield return WaitFor(() => Hooks.MatchStarts > starts && InGame.instance?.bridge?.Simulation != null, "The continued game", 60);
        yield return new WaitForSecondsRealtime(2);
        AssertEquals(Hooks.ResumedStates.Last(), kept2, "A continued game gives the state back");

        Hooks.State = new string('x', CbcApi.MaxBossStateLength);
        AssertEquals(BossHooks.SaveStates(), null, "A state that is too long is not saved");
        Hooks.State = "state";
        Hooks.Throwing.Add(nameof(IBossHooks.SaveState));
        AssertEquals(BossHooks.SaveStates(), null, "A SaveState that throws saves nothing");
        yield return ToMainMenu();
    }
}
