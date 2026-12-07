using System.Runtime.CompilerServices;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// A boss a mod adds, as the unit tests know it: registered once, before any test runs, and not available until a test
/// says so. A boss mod registers through the boss API (<c>ModCustomBoss</c>), which needs the game.
/// </summary>
internal static class StandInBoss
{
    public const string Name = "Standin";

    /// <summary>Whether it can be picked, like a boss's <c>IsAvailable</c></summary>
    public static bool Available { get; set; }

    /// <summary>What the registry calls it in this run</summary>
    public static BossType Boss { get; private set; }

    [ModuleInitializer]
    internal static void Register()
    {
        var (info, problem) = BossRegistry.Default.Register(Name, BossType.Bloonarius, () => Available,
            "the unit tests", new BossRating(0.75, 0.2, 4, 7), null, () => Rounds);
        Boss = info?.Id ?? throw new System.InvalidOperationException($"{Name} is not registered: {problem}");
    }

    /// <summary>Its own rounds, as <c>RoundSetJson</c> gives them</summary>
    private static string? Rounds => null;
}
