using System.Collections;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.GameOver;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The last boss getting through loses the game: its tier isn't beaten, and the game can still be retried for free or
/// continued later. The game takes a boss that got through away as it does a beaten one, which threw both away.
/// </summary>
public class LastBossLeakedTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        yield return StartCustomGame(new BossOptions {Tiers = 1, SpawnRounds = "40"}, Challenge(40).Build());
        var bridge = InGame.instance.bridge;
        var manager = bridge.Simulation.map.spawner.bossBloonManager;
        bridge.StartRound();
        yield return WaitFor(() => manager.CurrentBoss != null, "The last boss", 15);
        var boss = manager.CurrentBoss!;
        boss.SetPath(boss.path, boss.path.Length - 1, true);

        BossDefeatScreen? screen = null;
        yield return WaitFor(() => (screen = Object.FindObjectOfType<BossDefeatScreen>()) != null, "The defeat screen", 30);
        yield return new WaitForSecondsRealtime(1);
        Assert(!bridge.Simulation.gameWon, "A game lost to the last boss isn't won");
        AssertEquals(CustomBossState.HighestDefeatedTier, 0, "Defeated tiers");
        Assert(Store.Exists, "The lost game can be continued later");
        Assert(screen!.retryButton.gameObject.activeSelf, "Retry Last Round is offered");

        screen.retryButton.onClick.Invoke();
        yield return WaitForResume();
        AssertEquals(InGame.instance.bridge.GetCurrentRound() + 1, 40, "Round after Retry Last Round");
        Assert(!InGame.instance.bridge.Simulation.GameOver, "The game goes on after the retry");
        yield return ToMainMenu();
    }
}

/// <summary>
/// The banner names the boss that arrives in the first round after a retry too, and stays away when a retry puts back a
/// boss that was on the map already
/// </summary>
public class RetryBannerTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        yield return StartCustomGame(new BossOptions {Tiers = 2, SpawnRounds = "40,60", TierBosses = "Lych,Vortex"}, Challenge(39).Build());
        yield return PlayRound(false);
        yield return StartBossRound("a new game");
        yield return new WaitForSecondsRealtime(Visuals.BossHud.BannerSeconds + 0.5f);
        Assert(!BannerShown, "The banner is gone again");

        CustomBossRetries.RetryFrom(40, true);
        yield return WaitForResume();
        Assert(!BannerShown, "No banner before the round starts");
        yield return StartBossRound("the first round after a retry");

        // The boss stays: the next round's snapshot has it on the map
        yield return WaitFor(() => CustomBossRetries.HasLastRound(41), "Round 40 ending with the boss on the map", 120);
        yield return new WaitForSecondsRealtime(Visuals.BossHud.BannerSeconds + 0.5f);
        CustomBossRetries.RetryFrom(41, true);
        var shown = false;
        var start = Time.realtimeSinceStartup;
        yield return WaitFor(() =>
        {
            shown |= BannerShown;
            return Time.realtimeSinceStartup - start > 5;
        }, "Loading the round with the boss", 15);
        Assert(InGame.instance.bridge.Simulation.map.spawner.bossBloonManager.CurrentBoss != null, "The retry puts the boss back");
        Assert(!shown, "No banner for a boss that had arrived before");
        yield return ToMainMenu();
    }

    private static bool BannerShown => Visuals.BossHud.Banner is { } banner && banner.gameObject.activeSelf;

    private IEnumerator StartBossRound(string when)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        bridge.StartRound();
        yield return WaitFor(() => bridge.Simulation.map.spawner.bossBloonManager.CurrentBoss != null, $"The boss in {when}", 15);
        yield return null;
        Assert(BannerShown, $"The banner shows when the boss arrives in {when}");
        AssertEquals(Visuals.BossHud.BannerText!.Text.Shown(),
            ScreenText.Plain(Texts.TierArrives.T(1, Visuals.BossHud.Name(new BossOptions {TierBosses = "Lych"}.BossOf(1).Boss, false))),
            $"The banner in {when}");
    }
}

/// <summary>
/// A game that starts on a boss round goes back to before that boss when the round is retried: the round waits to be
/// started, with time to place towers. Its snapshot was taken once the boss had come, so the retry began in the middle of
/// the round with the boss on the map.
/// </summary>
public class RetryFirstBossRoundTest : ContinueTestBase
{
    protected override IEnumerator Run()
    {
        yield return StartCustomGame(new BossOptions {Tiers = 2, SpawnRounds = "40,60"}, Challenge(40).Build());
        yield return StartBossRound();
        yield return new WaitForSecondsRealtime(1);

        CustomBossRetries.RetryFrom(40, true);
        yield return WaitForResume();
        var bridge = InGame.instance.bridge;
        AssertEquals(bridge.GetCurrentRound() + 1, 40, "Round after the retry");
        Assert(!bridge.AreRoundsActive(), "The round waits to be started again");
        Assert(Manager.CurrentBoss == null, "The boss hasn't come yet after the retry");
        AssertEquals(InGame.instance.GetBloons().Count, 0, "Bloons on the map after the retry");

        yield return StartBossRound();
        AssertEquals(InGame.instance.GetBloons().ToArray().Count(bloon => bloon.bloonModel.isBoss && !bloon.bloonModel.isBossSegment), 1,
            "Bosses on the map in the retried round");
        yield return ToMainMenu();
    }

    private static BossBloonManager Manager => InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;

    private IEnumerator StartBossRound()
    {
        InGame.instance.bridge.StartRound();
        yield return WaitFor(() => Manager.CurrentBoss != null, "The first round's boss", 15);
    }
}
