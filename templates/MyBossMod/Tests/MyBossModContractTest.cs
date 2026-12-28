using BTD_Mod_Helper.Api;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;

namespace MyBossMod.Tests;

/// <summary>
/// Custom Boss Challenge's ready-made test: tier 1 is played through its skulls, a round that is retried, a game that is
/// continued and a victory, and every hook has to manage it. Needs Custom Boss Challenge 2.19.0 in the game's Mods folder.
/// </summary>
public class MyBossModContractTest : BossContractTest
{
    protected override ModCustomBoss Boss => ModContent.GetInstance<MyBoss>();
}

/// <summary>The same with tier 5 of the Elite boss</summary>
public class MyBossModEliteContractTest : BossContractTest
{
    protected override ModCustomBoss Boss => ModContent.GetInstance<MyBoss>();

    protected override bool Elite => true;

    protected override int Tier => 5;
}
