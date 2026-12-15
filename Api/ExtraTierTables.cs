using CustomBossChallenge.Config;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss mod says about its tiers 6 to 10 (#467): its own health and speed for them, in place of CBC's rule of
/// tier 5's times 1.5 for each tier. A boss of the game, or a mod boss without the tables, has the rule.
/// </summary>
internal static class ExtraTierTables
{
    /// <summary>
    /// The mod boss <paramref name="tier"/> of the setup is, or null for one of the game's and for a tier no boss is known for
    /// </summary>
    internal static IBossDefinition? DefinitionOf(BossOptions options, int tier)
    {
        if (tier <= TierMath.VanillaTiers || options.EntryOf(tier).IsRandom) return null;

        var (boss, _) = options.BossOf(tier);
        return BossList.IsModBoss(boss) ? BossApi.Default.Find(boss) : null;
    }

    /// <summary>
    /// The health and speed an extra tier is made from: the boss's tables, where it has them, else <paramref name="tier5"/>'s
    /// </summary>
    /// <param name="ownHealth">True when the health is the tier's own (a table's), so the rule of 1.5 times for each tier doesn't come on top</param>
    internal static TierScaling.Values Resolve(BossOptions options, int tier, TierScaling.Values tier5, out bool ownHealth)
    {
        ownHealth = false;
        if (DefinitionOf(options, tier) is not { } boss) return tier5;

        var elite = options.BossOf(tier).Elite;
        var index = tier - TierMath.VanillaTiers - 1;
        var values = tier5;
        var speed = elite ? boss.EliteExtraTierSpeed : boss.ExtraTierSpeed;
        if (speed != null && index >= 0 && index < speed.Count)
        {
            var ratio = tier5.Speed > 0 ? speed[index] / tier5.Speed : 1;
            values = values with {Speed = speed[index], SpeedFrames = tier5.SpeedFrames * ratio};
        }

        var health = elite ? boss.EliteExtraTierHealth : boss.ExtraTierHealth;
        if (health != null && index >= 0 && index < health.Count)
        {
            values = values with {MaxHealth = health[index]};
            ownHealth = true;
        }

        return values;
    }

    /// <summary>
    /// The health of the model a tier is made from, divided by the rule's factor for the tier, so the setup warnings and the
    /// tier cards, which multiply it by that factor, come to the boss's own health. Null for a tier that has no table.
    /// </summary>
    internal static double? HealthBase(BossOptions options, int tier)
    {
        var values = Resolve(options, tier, default, out var own);
        return own ? values.MaxHealth / TierMath.ExtraTierFactor(tier) : null;
    }

    /// <summary>The speed of a tier from the boss's table, or null when it has none</summary>
    internal static double? SpeedBase(BossOptions options, int tier)
    {
        if (DefinitionOf(options, tier) is not { } boss) return null;

        var table = options.BossOf(tier).Elite ? boss.EliteExtraTierSpeed : boss.ExtraTierSpeed;
        var index = tier - TierMath.VanillaTiers - 1;
        return table != null && index >= 0 && index < table.Count ? table[index] : null;
    }
}
