using System.Collections;
using Il2CppAssets.Scripts;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Visuals;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.UI_New.Pause;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A boss's message (#446) is counted in seconds of play: the game's own pause screen, which stops its time, doesn't use
/// it up unseen, and it goes when its time is over once the game plays again (#478)
/// </summary>
public class AnnouncerPauseTest : CustomBossTest
{
    private static bool Shown => GameObject.Find(Announcer.TextName) != null;

    protected override IEnumerator Run()
    {
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(CustomEditorDcm(), new BossOptions {Tiers = 1, SpawnRounds = "40"}));
        Announcer.Show("A message that waits for the game", 2);
        yield return WaitFor(() => Shown, "The message showing", 5);

        // The game's own pause screen, as the player opens it
        MenuManager.instance.OpenMenu(SceneNames.PauseScreenUI);
        yield return WaitFor(() => MenuManager.instance.GetCurrentMenu()?.TryCast<PauseScreen>() != null &&
                                   !MenuManager.instance.IsTransitioning, "Opening the pause screen");
        Log($"paused: time scale {Time.timeScale}");
        Assert(Time.timeScale == 0, $"The pause screen leaves the time scale at {Time.timeScale}");
        yield return new WaitForSecondsRealtime(4);
        Assert(Shown, "The message ran out while the game was paused");

        MenuManager.instance.GetCurrentMenu().Cast<PauseScreen>().ContinueClicked();
        yield return WaitFor(() => !MenuManager.instance.IsTransitioning && Time.timeScale > 0, "Playing again", 10);
        yield return WaitFor(() => !Shown, "The message going when the game plays again", 10);
        yield return ToMainMenu();
    }
}
