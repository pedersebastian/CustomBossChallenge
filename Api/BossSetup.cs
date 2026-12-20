using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss mod can ask about a setup that has its boss (#397): in <see cref="ModCustomBoss.SetupProblem"/> before a game,
/// and in the match from the hooks' contexts. It doesn't change after it is made, so unlike the contexts it can be kept.
/// Tiers are counted from 1.
/// </summary>
public sealed class BossSetup
{
    private readonly BossOptions options;

    internal BossSetup(BossOptions options, string? mode)
    {
        this.options = options;
        IsChimps = mode == BossOptions.ChimpsMode;
    }

    /// <summary>How many boss tiers the game has, 1 to 10. Tiers above 5 are stronger copies of tier 5.</summary>
    public int Tiers => TierMath.ClampTiers(options.Tiers);

    /// <summary>Whether it is played in CHIMPS</summary>
    public bool IsChimps { get; }

    /// <summary>
    /// Whether the boss plays one of the tiers, as a tier's boss or as the setup's boss for a tier that follows it or is
    /// Random. The setup's boss is not counted when every tier has another.
    /// </summary>
    public bool Uses(BossType boss) => options.Uses(boss);

    /// <summary>
    /// The boss of a tier. A tier that is Random and not yet picked (<see cref="IsRandom"/>) gives the setup's own boss here.
    /// </summary>
    public BossType BossOf(int tier) => options.BossOf(tier).Boss;

    /// <summary>Whether the tier is the Elite boss</summary>
    public bool IsElite(int tier) => options.EntryOf(tier) is {FollowsSetup: false} entry ? entry.Elite : options.Elite;

    /// <summary>
    /// Whether the tier's boss is picked when the game starts: only before a game, as in
    /// <see cref="ModCustomBoss.SetupProblem"/>. A match has no Random tiers.
    /// </summary>
    public bool IsRandom(int tier) => options.EntryOf(tier).IsRandom;
}
