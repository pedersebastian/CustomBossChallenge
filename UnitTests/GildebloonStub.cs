using System.Runtime.CompilerServices;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Gildebloon (#25) as the unit tests know it. In the mod it registers through the boss API (<c>GildebloonBoss</c>), which
/// needs the game; here the same name, host, availability and rating are registered by hand, once, before any test runs,
/// so the tests that read setups and codes with Gildebloon in them still do (#368).
/// </summary>
internal static class GildebloonStub
{
    public const string Name = "Gildebloon";

    /// <summary>What the registry calls it in this run</summary>
    public static BossType Boss { get; private set; }

    [ModuleInitializer]
    internal static void Register()
    {
        var (info, problem) = BossRegistry.Default.Register(Name, BossType.Bloonarius, () => Experimental.GildebloonAvailable,
            "the unit tests", new BossRating(0.75, 0.2, 4, 7), null, OwnRounds);
        Boss = info?.Id ?? throw new System.InvalidOperationException($"Gildebloon is not registered: {problem}");
    }

    /// <summary>What the mod's GildebloonBoss gives as its rounds: the file the mod brings</summary>
    private static string? OwnRounds()
    {
        using var stream = typeof(ChimpsRoundSet).Assembly.GetManifestResourceStream(ChimpsRoundSet.ResourceName("gildebloon"));
        if (stream == null) return null;
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }
}
