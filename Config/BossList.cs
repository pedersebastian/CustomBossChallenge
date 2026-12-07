using System.Collections.Generic;
using System.Linq;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Config;

/// <summary>
/// Every boss the mod knows: the game's own seven, and the ones other mods add through the boss API (#363), which
/// <see cref="BossRegistry.Default"/> holds. The game's BossType can't get a new value, so a mod boss is a number the
/// game doesn't use, with a name of its own. Anything that lists the bosses, turns one into a name or reads one from a
/// name goes through here instead of the enum, or a mod boss would be missing, or called "1000". Kept free of the game's
/// types for the unit tests.
/// </summary>
public static class BossList
{
    private static BossRegistry Registry => BossRegistry.Default;

    /// <summary>The game's own bosses, in the game's order</summary>
    public static BossType[] Vanilla => Registry.Vanilla;

    /// <summary>
    /// Every boss the mod knows, the game's first and then the mod bosses by name; for reading setups, whether or not
    /// a boss can be played. The same array until a boss registers.
    /// </summary>
    public static BossType[] All => Registry.Ids;

    /// <summary>The bosses that can be picked and played now: the game's, and the mod bosses that say they can</summary>
    public static BossType[] Available => Registry.Available();

    /// <summary>What Random draws a boss from: <see cref="Available"/>, each as often as its weight. Only for drawing.</summary>
    public static BossType[] RandomPool => Registry.RandomPool();

    /// <summary>
    /// The game boss that stands in for a mod boss wherever the game needs one of its own: its boss data, the boss
    /// event rounds. A mod boss may be made from Bloonarius, which has no boss panel of its own.
    /// </summary>
    public static BossType Host(BossType boss) => Registry.Host(boss);

    /// <summary>Whether the boss is a mod's own instead of one of the game's</summary>
    public static bool IsModBoss(BossType boss) => Registry.IsMod(boss);

    /// <summary>Whether the mod knows the boss</summary>
    public static bool IsKnown(BossType boss) => Registry.IsKnown(boss);

    /// <summary>Whether the boss can be played now: a boss of the game, or a mod boss that is on</summary>
    public static bool IsAvailable(BossType boss) => Registry.IsAvailable(boss);

    /// <summary>The boss's name, e.g. "Lych" or "TestBoss"; the game's own name for its bosses</summary>
    public static string Name(BossType boss) => Registry.Name(boss);

    /// <summary>The names of <see cref="All"/></summary>
    public static IEnumerable<string> AllNames => All.Select(Name);

    /// <summary>
    /// The boss with the name, or a placeholder that keeps the name when no mod has added one (#373): for names read from a
    /// file or a code. Null for a name no boss can have.
    /// </summary>
    public static bool Resolve(string? name, out BossType boss)
    {
        var info = Registry.Resolve(name);
        boss = info?.Id ?? default;
        return info != null;
    }

    /// <summary>Whether the boss is only a name that was read, because the mod that adds it isn't installed</summary>
    public static bool IsMissing(BossType boss) => Registry.IsMissing(boss);

    /// <summary>The boss with the name, any case; a number is not a name here</summary>
    public static bool TryParse(string? name, out BossType boss) => Registry.TryParse(name, out boss);
}
