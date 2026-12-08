using System;
using System.Collections.Generic;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The whole boss: a name, the game boss it is made from, and the health and speed of each tier. CBC makes the models
/// (<c>TestBoss1</c> to <c>TestBoss5</c> and <c>TestBossElite1</c> to <c>TestBossElite5</c>) from the host's, and plays it
/// as the host: no look, no rounds of its own, and of the hooks only what it saves with a round.
/// </summary>
public sealed class TestBossDefinition : ModCustomBoss
{
    /// <summary>The name the tests look for. It is stored in setups and codes, so it never changes.</summary>
    public const string BossNameText = "TestBoss";

    /// <summary>Set to 1 by the in-game tests' runner; without it the boss stays out of the Boss Creator</summary>
    public const string SwitchVariable = "CBC_TESTBOSS";

    public override string BossName => BossNameText;

    // Bloonarius has no boss panel of its own to look different
    public override BossType Host => BossType.Bloonarius;

    // The version of the API this was written for: a const, copied in when the boss is built, on purpose
    public override int ApiVersion => CbcApi.Version;

    // Numbers the tests can tell from Bloonarius's and from each other
    public override IReadOnlyList<int> TierHealth => [2000, 4000, 6000, 8000, 10000];

    public override IReadOnlyList<int> EliteTierHealth => [3000, 6000, 9000, 12000, 15000];

    public override IReadOnlyList<float> TierSpeed => [1.0f, 1.1f, 1.2f, 1.3f, 1.4f];

    public override IReadOnlyList<float> EliteTierSpeed => [1.5f, 1.6f, 1.7f, 1.8f, 1.9f];

    /// <summary>What it saves with each round, for the test to find again</summary>
    public const string SavedText = "TestBoss was here";

    /// <summary>What the last match start gave back</summary>
    public static string? LastResumed { get; private set; }

    public override void OnMatchStart(BossMatchContext context) => LastResumed = context.ResumedState;

    public override string? SaveState(BossMatchContext context) => SavedText;

    /// <summary>Only when the tests ask for it, so a copy left in Mods is not a boss in the Boss Creator</summary>
    public override bool IsAvailable => Environment.GetEnvironmentVariable(SwitchVariable) == "1";
}
