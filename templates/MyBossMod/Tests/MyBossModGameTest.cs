using System.Collections;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace MyBossMod.Tests;

/// <summary>
/// A game with the boss starts and has its model. Give each test class a name that starts with your mod's: tests are
/// picked by class name, whichever mod they are in.
/// </summary>
public class MyBossModGameTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var boss = ModContent.GetInstance<MyBoss>();
        Assert(boss.IsRegistered, "Custom Boss Challenge added the boss (the log says why when it didn't)");

        yield return StartBossGame(new BossTestSetup(boss.Boss) {Tiers = 1});

        var model = InGame.instance.bridge.Model;
        Assert(model.GetBloon(boss.ModelId(false, 1)) != null, "The game has the boss's model for tier 1");

        yield return ToMainMenu();
    }
}
