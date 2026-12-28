using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Api.Testing;

/// <summary>The boss of one tier of a <see cref="BossTestSetup"/> with a boss per tier</summary>
/// <param name="Boss">The boss, the game's or a mod's (<see cref="ModCustomBoss.Boss"/>)</param>
/// <param name="Elite">Whether the tier is its Elite</param>
public readonly record struct BossTestTier(BossType Boss, bool Elite = false);

/// <summary>The custom game a test of a boss mod plays, for <see cref="BossModTest.StartBossGame"/></summary>
public sealed class BossTestSetup
{
    public BossTestSetup(BossType boss) => Boss = boss;

    /// <summary>The boss of every tier: <see cref="ModCustomBoss.Boss"/></summary>
    public BossType Boss { get; }

    /// <summary>Whether the tiers are the Elite boss</summary>
    public bool Elite { get; init; }

    /// <summary>How many boss tiers, 1 to 10</summary>
    public int Tiers { get; init; } = CbcApi.Tiers;

    /// <summary>The round each tier arrives on, or null for the usual ones (40, 60, 80, ...)</summary>
    public IReadOnlyList<int>? SpawnRounds { get; init; }

    /// <summary>
    /// Whether the match plays Boss Event Rounds: the boss's own (<see cref="ModCustomBoss.RoundSetJson"/>), or its host's
    /// when it brings none. Off, as before, the match has the usual rounds.
    /// </summary>
    public bool BossEventRounds { get; init; }

    /// <summary>
    /// The round the game starts on, or null for the challenge's own: 39 with the first tier on 40 gets to the boss at once
    /// </summary>
    public int? FirstRound { get; init; }

    /// <summary>
    /// The lives the game starts with, or null for the challenge's own. A game started near the boss's round has no towers,
    /// so the rounds' bloons take the lives: give it plenty (5000, say) when the test waits for a tier.
    /// </summary>
    public int? Lives { get; init; }

    /// <summary>The map by the game's name for it, such as <c>"Cornfield"</c>, or null for the Tutorial one. Since CBC 2.19.0.</summary>
    public string? Map { get; init; }

    /// <summary>The cash the game starts with, or null for the challenge's own. Since CBC 2.19.0.</summary>
    public int? Cash { get; init; }

    /// <summary>
    /// The match's Boss Health, 1 for the boss's own and 0.05 for a boss that is beaten soon, or null for the challenge's own.
    /// Since CBC 2.19.0.
    /// </summary>
    public float? BossHealth { get; init; }

    /// <summary>
    /// The match's Boss Speed, 1 for the boss's own and 0.2 for one that stays on the map while the test looks at it, or null
    /// for the challenge's own. Since CBC 2.19.0.
    /// </summary>
    public float? BossSpeed { get; init; }

    /// <summary>Whether the match is played in CHIMPS (<see cref="BossSetup.IsChimps"/>)</summary>
    public bool Chimps { get; init; }

    /// <summary>
    /// The boss of each tier, from tier 1, for a setup with several bosses; null, the default, for <see cref="Boss"/> on
    /// every tier. Tiers past the end of the list have <see cref="Boss"/>.
    /// </summary>
    public IReadOnlyList<BossTestTier>? TierBosses { get; init; }

    /// <summary>
    /// Whether the test means to start a setup the boss refuses (<see cref="ModCustomBoss.SetupProblem"/>). Without it,
    /// <see cref="BossModTest.StartBossGame"/> fails the test with the problem, as the Boss Creator's Play would refuse it.
    /// </summary>
    public bool IgnoreProblem { get; init; }

    internal string? Mode => Chimps ? BossOptions.ChimpsMode : null;

    internal BossOptions Options => new BossOptions
    {
        Boss = Boss, Elite = Elite, Tiers = Tiers, BossEventRounds = BossEventRounds,
        SpawnRounds = SpawnRounds == null ? null : string.Join(",", SpawnRounds),
        TierBosses = TierBosses == null
            ? null
            : string.Join(",", TierBosses.Select(tier => BossList.Name(tier.Boss) + (tier.Elite ? "Elite" : "")))
    }.Sanitized();
}
