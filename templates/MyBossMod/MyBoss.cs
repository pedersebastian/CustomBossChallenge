using System.Collections.Generic;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;

namespace MyBossMod;

/// <summary>
/// The smallest boss: a name, the game boss it is made from, and the health and speed of each tier. Everything else has a
/// default, so it looks and behaves like its host. <see cref="SetupProblem"/> shows how a boss refuses a setup, with a text
/// of its own.
/// </summary>
public sealed class MyBoss : ModCustomBoss
{
    // Saved in setups and share codes: never change it once the boss is out
    public override string BossName => "MyBoss";

    public override BossType Host => BossType.Bloonarius;

    // Write exactly this: the number is copied into your DLL when you build it
    public override int ApiVersion => CbcApi.Version;

    // The oldest Custom Boss Challenge the boss runs on. The build on GitHub is made against this release of it
    // (.github/workflows/build.yml), so set it to the newest "since CBC x.y.z" of what you use.
    public override string MinCbcVersion => "2.18.0";

    public override IReadOnlyList<int> TierHealth => [20_000, 80_000, 350_000, 1_000_000, 3_000_000];

    public override IReadOnlyList<int> EliteTierHealth => [45_000, 200_000, 900_000, 2_500_000, 7_000_000];

    public override IReadOnlyList<float> TierSpeed => [1.0f, 1.0f, 1.1f, 1.1f, 1.2f];

    // Optional: your own health for tiers 6-10 (a game can have ten tiers). Left out, each is 1.5 times the one before.
    // Also optional: ExtraTierSpeed, the Elite tables, and ChangeExtraTier(context) to change a tier's model.
    // public override IReadOnlyList<int>? ExtraTierHealth => [4_500_000, 7_000_000, 10_000_000, 14_000_000, 20_000_000];

    /// <summary>The most tiers a game with the boss may have: an example of a rule of your own</summary>
    public const int MaxTiers = 8;

    // A text of the mod's own: the English is here, the other languages in Localization/<Language>.json under
    // "MyBossMod-MyBossTooManyTiers"
    private static readonly string TooManyTiers =
        ModContent.Localize<ModMain>("MyBossTooManyTiers", "MyBoss can be in a game of at most {0} tiers");

    // Null when the setup can be played. Asked often, also by Random: keep it quick and change nothing here.
    public override string? SetupProblem(BossSetup setup) =>
        setup.Tiers > MaxTiers ? string.Format(CbcText.Shape(TooManyTiers.Localize()), MaxTiers) : null;
}
