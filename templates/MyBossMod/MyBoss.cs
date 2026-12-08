using System.Collections.Generic;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;

namespace MyBossMod;

/// <summary>
/// The smallest boss: a name, the game boss it is made from, and the health and speed of each tier. Everything else has a
/// default, so it looks and behaves like its host.
/// </summary>
public sealed class MyBoss : ModCustomBoss
{
    // Saved in setups and share codes: never change it once the boss is out
    public override string BossName => "MyBoss";

    public override BossType Host => BossType.Bloonarius;

    // Write exactly this: the number is copied into your DLL when you build it
    public override int ApiVersion => CbcApi.Version;

    public override IReadOnlyList<int> TierHealth => [20_000, 80_000, 350_000, 1_000_000, 3_000_000];

    public override IReadOnlyList<int> EliteTierHealth => [45_000, 200_000, 900_000, 2_500_000, 7_000_000];

    public override IReadOnlyList<float> TierSpeed => [1.0f, 1.0f, 1.1f, 1.1f, 1.2f];
}
