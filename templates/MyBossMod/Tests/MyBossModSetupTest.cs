using System.Collections;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Api.Testing;

namespace MyBossMod.Tests;

/// <summary>
/// The boss refuses a setup with too many tiers, as Play would, and in a game it can play its first tier arrives
/// </summary>
public class MyBossModSetupTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var boss = ModContent.GetInstance<MyBoss>();
        Assert(boss.IsRegistered, boss.RegistrationProblem ?? "Custom Boss Challenge added the boss");

        var tooMany = new BossTestSetup(boss.Boss) {Tiers = MyBoss.MaxTiers + 1};
        Assert(SetupProblemOf(tooMany) != null, "A setup with too many tiers can't be played");

        var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40]};
        AssertEquals(SetupProblemOf(setup), null, "A setup with one tier can");

        // Start on round 39, so the first tier comes with the next round
        yield return StartBossGame(setup, dcm => dcm.startRules.round = 39);
        yield return WaitForTier(1);
        Assert(boss.TryParseModelId(BossOnMap?.bloonModel.id, out _, out var tier) && tier == 1, "The boss's tier 1 is on the map");
        Assert(HookCalls(boss, nameof(boss.OnSpawn)) > 0, "CBC told the boss its tier spawned");

        yield return ToMainMenu();
    }
}
