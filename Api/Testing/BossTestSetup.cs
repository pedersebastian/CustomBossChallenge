using System.Collections.Generic;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Api.Testing;

/// <summary>The custom game a test of a boss mod plays, for <see cref="BossModTest.StartBossGame"/></summary>
public sealed class BossTestSetup
{
    public BossTestSetup(BossType boss) => Boss = boss;

    /// <summary>The boss of every tier: <see cref="ModCustomBoss.Boss"/></summary>
    public BossType Boss { get; }

    public bool Elite { get; init; }

    /// <summary>How many boss tiers, 1 to 10</summary>
    public int Tiers { get; init; } = CbcApi.Tiers;

    /// <summary>The round each tier arrives on, or null for the usual ones (40, 60, 80, ...)</summary>
    public IReadOnlyList<int>? SpawnRounds { get; init; }

    internal BossOptions Options => new BossOptions
    {
        Boss = Boss, Elite = Elite, Tiers = Tiers,
        SpawnRounds = SpawnRounds == null ? null : string.Join(",", SpawnRounds)
    }.Sanitized();
}
