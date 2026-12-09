using System.Linq;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Api;

/// <summary>
/// The version of the API boss mods write against (#363), and the check of what a boss asks for. Kept free of the game's
/// types for the unit tests.
/// </summary>
public static class CbcApi
{
    /// <summary>The mutator the game dresses the bloons a boss sends in with</summary>
    public static string BossSkinMutator => "BossSkinMutator";

    /// <summary>The longest <see cref="ModCustomBoss.SaveState"/> CBC saves</summary>
    public static int MaxBossStateLength => 4096;

    /// <summary>
    /// The version of the boss API. It goes up only for a change that can break a boss built against the one before:
    /// something public removed or its signature changed, or a hook that means something else. Adding to the API leaves
    /// it as it is. A boss that asks for a higher one than this CBC has is refused. A <c>const</c> on purpose: a boss
    /// that uses it as its <c>ApiVersion</c> gets the version it was built against copied into it, which is what the
    /// check wants to know. What a boss mod reads about CBC while it runs must be a property, like
    /// <see cref="CbcVersion"/>.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// The oldest <see cref="Version"/> whose bosses this CBC still runs. It goes up with <see cref="Version"/>, unless
    /// CBC keeps what the older bosses use working.
    /// </summary>
    internal const int OldestVersion = 1;

    /// <summary>
    /// The version of the running Custom Boss Challenge, like "2.17.0": what <c>MinCbcVersion</c> is compared with
    /// </summary>
    public static string CbcVersion => ModHelperData.Version;

    /// <summary>
    /// What is wrong with the versions a boss asks for, or null when this CBC can run it
    /// </summary>
    /// <param name="apiVersion">The API version the boss was written for</param>
    /// <param name="minCbcVersion">The lowest version of CBC itself it works with, like "2.17.0"; empty for any</param>
    /// <param name="cbcVersion">The version of this CBC</param>
    /// <param name="oldest">The oldest API version run; only a test gives another</param>
    /// <param name="newest">The newest API version run; only a test gives another</param>
    internal static string? Problem(int apiVersion, string? minCbcVersion, string cbcVersion,
        int oldest = OldestVersion, int newest = Version)
    {
        if (apiVersion < 1) return $"its API version {apiVersion} is not a version of the boss API";
        if (apiVersion > newest) return $"it was written for boss API version {apiVersion}, and this Custom Boss Challenge has {newest}: update it";
        if (apiVersion < oldest) return $"it was written for boss API version {apiVersion}, and this Custom Boss Challenge only runs {oldest} to {newest}: the boss mod needs an update";
        if (string.IsNullOrWhiteSpace(minCbcVersion)) return null;

        if (!System.Version.TryParse(minCbcVersion.Trim(), out var wanted)) return $"its lowest version of Custom Boss Challenge, {minCbcVersion}, is not a version";
        return System.Version.TryParse(cbcVersion, out var have) && have < wanted
            ? $"it needs Custom Boss Challenge {minCbcVersion} or newer, and this is {cbcVersion}: update it"
            : null;
    }

    /// <summary>The number of tiers a boss gives its own health and speed for: the game's five</summary>
    public static int Tiers => 5;

    /// <summary>The highest <c>RandomWeight</c> a boss can have; a higher one counts as this</summary>
    public static int MaxRandomWeight => Config.BossRegistry.MaxRandomWeight;

    /// <summary>
    /// What is wrong with a name for a boss, or null when a boss can have it: letters and digits, starting with a letter,
    /// at most 32 long, not ending with a digit or with "Elite", and not "Random" or the name of one of CBC's round sets.
    /// Whether another boss has the name already is not checked here.
    /// </summary>
    public static string? NameProblem(string? name) => Config.BossRegistry.NameProblem(name);

    /// <summary>
    /// The name of a boss, the game's or a mod's, as setups and share codes store it: what a boss mod needs to tell the
    /// bosses of a mixed setup apart (<see cref="BossSetup.BossOf"/>).
    /// </summary>
    public static string NameOf(BossType boss) => Config.BossRegistry.Default.Name(boss);

    /// <summary>
    /// The game boss a boss plays as (a mod boss's <c>Host</c>), or the boss itself for one of the game's
    /// </summary>
    public static BossType HostOf(BossType boss) => Config.BossRegistry.Default.Host(boss);

    /// <summary>Whether the boss is one a mod added, rather than one of the game's.</summary>
    public static bool IsModBoss(BossType boss) => Config.BossRegistry.Default.IsMod(boss);

    /// <summary>
    /// What is wrong with a boss's health and speed tables, or null: each has a number for each of the five tiers, health
    /// a whole number above zero and speed above zero
    /// </summary>
    internal static string? TablesProblem(System.Collections.Generic.IReadOnlyList<int>? health,
        System.Collections.Generic.IReadOnlyList<int>? eliteHealth, System.Collections.Generic.IReadOnlyList<float>? speed,
        System.Collections.Generic.IReadOnlyList<float>? eliteSpeed)
    {
        foreach (var (name, table) in new[] {("TierHealth", health), ("EliteTierHealth", eliteHealth)})
        {
            if (table == null || table.Count != Tiers) return $"{name} needs a number for each of the {Tiers} tiers";
            if (table.Any(value => value <= 0)) return $"{name} has a health that is not above zero";
        }

        foreach (var (name, table) in new[] {("TierSpeed", speed), ("EliteTierSpeed", eliteSpeed)})
        {
            if (table == null || table.Count != Tiers) return $"{name} needs a number for each of the {Tiers} tiers";
            if (table.Any(value => !(value > 0) || float.IsInfinity(value))) return $"{name} has a speed that is not above zero";
        }

        return null;
    }
}
