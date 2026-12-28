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
    /// The version of the running Custom Boss Challenge, like "2.18.0": what <c>MinCbcVersion</c> is compared with
    /// </summary>
    public static string CbcVersion => PretendVersion ?? ModHelperData.Version;

    /// <summary>
    /// The environment variable that makes a Debug build say it is another version, like "2.18.0": a boss mod made for the
    /// release that comes next can then be run against a build of the branch, whose own version is the last release's until the
    /// release is made. A Release build ignores it, so a player's CBC always tells its own version.
    /// </summary>
    public const string PretendVersionVariable = "CBC_PRETEND_VERSION";

    private static string? PretendVersion =>
#if DEBUG
        System.Environment.GetEnvironmentVariable(PretendVersionVariable) is { Length: > 0 } pretend && ParseVersion(pretend) != null ? pretend : null;
#else
        null;
#endif

    /// <summary>
    /// What is wrong with the versions a boss asks for, or null when this CBC can run it
    /// </summary>
    /// <param name="apiVersion">The API version the boss was written for</param>
    /// <param name="minCbcVersion">The lowest version of CBC itself it works with, like "2.18.0"; empty for any</param>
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

        if (ParseVersion(minCbcVersion) is not { } wanted) return $"its lowest version of Custom Boss Challenge, {minCbcVersion}, is not a version";
        return ParseVersion(cbcVersion) is { } have && have < wanted
            ? $"it needs Custom Boss Challenge {minCbcVersion} or newer, and this is {cbcVersion}: update it"
            : null;
    }

    /// <summary>
    /// A version like "2.18.0", without what comes after a "-" or "+" ("2.18.0-beta" is 2.18.0), or null (#420)
    /// </summary>
    private static System.Version? ParseVersion(string text)
    {
        var plain = text.Trim().Split('-', '+')[0];
        return System.Version.TryParse(plain, out var version) ? version : null;
    }

    /// <summary>The highest <c>DifficultyWeight</c> a boss can have: twice Phayze's</summary>
    public static double MaxDifficultyWeight => 2;

    /// <summary>The highest <c>SkullWeight</c> a boss can have</summary>
    public static double MaxSkullWeight => 1;

    /// <summary>The most skulls a boss's tiers can have in the game, <c>OwnSkulls</c> and <c>EliteOwnSkulls</c></summary>
    public static int MaxOwnSkulls => Config.SkullMath.MaxSkulls;

    /// <summary>
    /// What is wrong with a boss's numbers for the difficulty rating, or null (#420): a weight from 0 to
    /// <see cref="MaxDifficultyWeight"/>, a skull weight from 0 to <see cref="MaxSkullWeight"/>, and skulls from 0 to
    /// <see cref="MaxOwnSkulls"/>. Anything else would put any setup with the boss at 1 or 10 stars.
    /// </summary>
    internal static string? RatingProblem(double difficultyWeight, double skullWeight, int ownSkulls, int eliteOwnSkulls)
    {
        if (!(difficultyWeight >= 0 && difficultyWeight <= MaxDifficultyWeight))
        {
            return $"its DifficultyWeight {difficultyWeight} is not from 0 to {MaxDifficultyWeight}";
        }
        if (!(skullWeight >= 0 && skullWeight <= MaxSkullWeight)) return $"its SkullWeight {skullWeight} is not from 0 to {MaxSkullWeight}";
        foreach (var (name, skulls) in new[] {("OwnSkulls", ownSkulls), ("EliteOwnSkulls", eliteOwnSkulls)})
        {
            if (skulls < 0 || skulls > MaxOwnSkulls) return $"its {name} {skulls} is not from 0 to {MaxOwnSkulls}";
        }

        return null;
    }

    /// <summary>
    /// The key a match's seed is saved under next to the bosses' states. Not a name a boss can have, since names are
    /// letters and digits (<see cref="NameProblem"/>).
    /// </summary>
    internal const string SeedKey = "#seed";

    /// <summary>A seed for a new match</summary>
    internal static int NewSeed() => System.Random.Shared.Next(1, int.MaxValue);

    /// <summary>
    /// The seed the hooks of one boss get (<see cref="BossMatchContext.Seed"/>), from the match's and the boss's name: two
    /// bosses of a match that draw for the same position, the round say, would otherwise get the same numbers. Only the match's
    /// seed is saved, so this must give the same for the same two in every version: a continued game would draw differently.
    /// </summary>
    internal static int SeedFor(int matchSeed, string bossName)
    {
        // FNV-1a: string.GetHashCode gives another number in each run
        var hash = bossName.Aggregate(14695981039346656037UL, (sum, letter) => unchecked((sum ^ letter) * 1099511628211UL));
        return (int) (Mix(hash ^ unchecked((ulong) matchSeed)) % int.MaxValue) + 1;
    }

    /// <summary>The seed a saved text holds, or null when it isn't one</summary>
    internal static int? ParseSeed(string? text) => int.TryParse(text, System.Globalization.NumberStyles.None,
        System.Globalization.CultureInfo.InvariantCulture, out var seed) && seed > 0 ? seed : null;

    /// <summary>
    /// A random generator that gives the same numbers for the same <paramref name="seed"/>, <paramref name="position"/> and
    /// <paramref name="stream"/>, in this run or after a retry or a continued game, which a <see cref="System.Random"/> the
    /// boss keeps would not: it starts over, or stands somewhere else, after the game is loaded. Since CBC 2.18.0.
    /// </summary>
    /// <param name="seed">The match's seed: <c>Seed</c> on the hooks' contexts</param>
    /// <param name="position">What the draw is for, which must not depend on what happened since the saved round: the round,
    /// the tier, or the number of the attack in that tier. Not the frame, or a count of draws made so far.</param>
    /// <param name="stream">Tells apart draws for different things at the same position</param>
    public static System.Random RandomAt(int seed, long position, int stream = 0)
    {
        var x = Mix(unchecked((ulong) seed) * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL);
        x = Mix(x ^ unchecked((ulong) position));
        x = Mix(x ^ unchecked((ulong) stream) * 0xD6E8FEB86659FD93UL);
        return new System.Random(unchecked((int) (x >> 32) ^ (int) x));
    }

    /// <summary>SplitMix64's mixing step</summary>
    private static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>The number of tiers a boss gives its own health and speed for: the game's five</summary>
    public static int Tiers => 5;

    /// <summary>How many tiers above <see cref="Tiers"/> a setup can have: tiers 6 to 10. Since CBC 2.18.0.</summary>
    public static int ExtraTiers => 5;

    /// <summary>
    /// The entry of a table with one for each tier, such as how many minions each sends: the first is tier 1's. A tier past the
    /// end gets the last one, so a table of five does for tiers 6 to 10 too. Since CBC 2.19.0.
    /// </summary>
    /// <exception cref="System.ArgumentException">The table is empty</exception>
    public static T ForTier<T>(System.Collections.Generic.IReadOnlyList<T> table, int tier) =>
        table.Count == 0
            ? throw new System.ArgumentException("The table has no entry for any tier", nameof(table))
            : table[System.Math.Clamp(tier, 1, table.Count) - 1];

    /// <summary>The highest <c>RandomWeight</c> a boss can have; a higher one counts as this</summary>
    public static int MaxRandomWeight => Config.BossRegistry.MaxRandomWeight;

    /// <summary>
    /// What is wrong with a name for a boss, or null when a boss can have it: letters and digits, starting with a letter,
    /// at most 32 long, not ending with a digit or with "Elite", and not "Random", "Default" or the name of one of CBC's
    /// round sets.
    /// Whether another boss has the name already is not checked here.
    /// </summary>
    public static string? NameProblem(string? name) =>
        // The registry trims, but registering the boss refuses the name as it is: the models are named with it (#420, #478)
        name != null && name != name.Trim() ? $"the name \"{name}\" has spaces around it" : Config.BossRegistry.NameProblem(name);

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

    /// <summary>
    /// What is wrong with a boss's tables for tiers 6 to 10, or null. A table is either left out (null) or has a number for
    /// each of the <see cref="ExtraTiers"/> extra tiers, health a whole number above zero and speed above zero.
    /// </summary>
    internal static string? ExtraTablesProblem(System.Collections.Generic.IReadOnlyList<int>? health,
        System.Collections.Generic.IReadOnlyList<int>? eliteHealth, System.Collections.Generic.IReadOnlyList<float>? speed,
        System.Collections.Generic.IReadOnlyList<float>? eliteSpeed)
    {
        foreach (var (name, table) in new[] {("ExtraTierHealth", health), ("EliteExtraTierHealth", eliteHealth)})
        {
            if (table == null) continue;
            if (table.Count != ExtraTiers) return $"{name} needs a number for each of the {ExtraTiers} tiers above {Tiers}, or null";
            if (table.Any(value => value <= 0)) return $"{name} has a health that is not above zero";
        }

        foreach (var (name, table) in new[] {("ExtraTierSpeed", speed), ("EliteExtraTierSpeed", eliteSpeed)})
        {
            if (table == null) continue;
            if (table.Count != ExtraTiers) return $"{name} needs a number for each of the {ExtraTiers} tiers above {Tiers}, or null";
            if (table.Any(value => !(value > 0) || float.IsInfinity(value))) return $"{name} has a speed that is not above zero";
        }

        return null;
    }

    /// <summary>What is wrong with a boss's colours of tiers 6 to 10, or null: five hex codes like "#FF8800", or null</summary>
    internal static string? ExtraColoursProblem(System.Collections.Generic.IReadOnlyList<string>? colours)
    {
        if (colours == null) return null;
        return colours.Count != ExtraTiers
            ? $"ExtraTierColours needs a colour for each of the {ExtraTiers} tiers above {Tiers}, or null"
            : ColourProblem(colours, "ExtraTierColours");
    }

    /// <summary>What is wrong with the colours of a body, or null</summary>
    internal static string? BodyColoursProblem(System.Collections.Generic.IReadOnlyList<string>? colours)
    {
        if (colours == null) return null;
        return colours.Count is < Config.BodyColours.Fewest or > Config.BodyColours.Most
            ? $"BodyColours needs {Config.BodyColours.Fewest} to {Config.BodyColours.Most} colours, from the dark parts to the light ones, or null"
            : ColourProblem(colours, "BodyColours");
    }

    private static string? ColourProblem(System.Collections.Generic.IReadOnlyList<string> colours, string of)
    {
        var wrong = colours.FirstOrDefault(colour => colour is not {Length: 7} || colour[0] != '#' || !colour.Skip(1).All(System.Uri.IsHexDigit));
        return colours.Contains(null!) || wrong != null ? $"{of} has \"{wrong}\", which is not a colour like \"#FF8800\"" : null;
    }
}
