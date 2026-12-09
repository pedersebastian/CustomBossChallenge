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

        // Starts on round 39 with the tier on 40, and lives to spare: the game has no towers
        var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 5000};
        AssertEquals(SetupProblemOf(setup), null, "A setup with one tier can");

        yield return StartBossGame(setup);
        yield return WaitForTier(1);
        Assert(boss.TryParseModelId(BossOnMap?.bloonModel.id, out _, out var tier) && tier == 1, "The boss's tier 1 is on the map");
        Assert(HookCalls(boss, nameof(boss.OnSpawn)) > 0, "CBC told the boss its tier spawned");

        yield return ToMainMenu();
    }
}
