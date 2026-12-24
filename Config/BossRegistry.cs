using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppAssets.Scripts.Data.Boss;

namespace CustomBossChallenge.Config;

/// <summary>
/// What the difficulty rating needs to know about a boss the game doesn't have (#363): how much harder it is than
/// Bloonarius, what each skull more than its own adds, and how many skulls it has. A boss that says nothing counts as an
/// average boss, like a Random tier.
/// </summary>
public sealed record BossRating(double Weight, double SkullWeight, int Skulls, int EliteSkulls)
{
    public static BossRating Average { get; } = new(DifficultyRating.RandomBossWeight, DifficultyRating.RandomSkullWeight,
        DifficultyRating.RandomOwnSkulls(false), DifficultyRating.RandomOwnSkulls(true));
}

/// <summary>
/// One boss the mod knows: the game's own, or one a boss mod added through the API (#363)
/// </summary>
/// <param name="Id">The value the mod uses for the boss. A mod boss's is handed out when it registers, and is never
/// stored: files, codes and the game only ever see <see cref="Name"/></param>
/// <param name="Host">The game boss the mod boss is made from, and plays as wherever the game needs one of its own</param>
/// <param name="IsAvailable">Whether it can be picked and played now</param>
/// <param name="Source">The mod it comes from, for messages; null for the game's own</param>
/// <param name="Tag">What registered it, so the mod can find the definition again</param>
/// <param name="RoundSetJson">Asked for when the boss's own round set is needed, in the game's JSON format
/// (<see cref="ChimpsRoundSet"/>), null when the boss plays its host's rounds. Not read at registration, so what it gives
/// can be changed later (the tests do)</param>
/// <param name="RandomWeight">How often Random picks it next to a game boss (1): 0 keeps it out of Random</param>
/// <param name="IsPlaceholder">A name that was read from a file or a code, and nobody has registered a boss for: it keeps
/// the name, can't be played and is saved back as it was (#373). A boss that registers under the name later takes its place.</param>
public sealed record BossInfo(BossType Id, string Name, BossType Host, bool IsMod, Func<bool> IsAvailable, string? Source,
    BossRating? Rating, object? Tag, Func<string?>? RoundSetJson = null, int RandomWeight = 1, bool IsPlaceholder = false);

/// <summary>
/// The bosses the mod knows: the game's seven, and the ones other mods add (#363). Kept free of the game's types for the
/// unit tests, which make registries of their own. <see cref="BossList"/> is the one the mod uses, <see cref="Default"/>.
/// <br/>
/// A mod boss is a <see cref="BossType"/> value the game doesn't use, since the game's enum can't get a new one. The
/// values are handed out in the order the bosses register, which can differ between runs, so nothing may store one:
/// everything stored goes by name (Persistence/BossNameConverter).
/// </summary>
public sealed class BossRegistry
{
    /// <summary>
    /// The first value handed to a mod boss. The game's own bosses are 0 to 6, and a game that adds a few more is still
    /// far below it.
    /// </summary>
    public const int FirstModId = 1000;

    /// <summary>The most often Random may pick a mod boss, next to the game's bosses at 1</summary>
    public const int MaxRandomWeight = 10;

    /// <summary>The longest name a boss can have</summary>
    public const int MaxNameLength = 32;

    /// <summary>The registry the mod uses</summary>
    public static BossRegistry Default { get; } = new();

    private readonly object gate = new();
    // Written under the gate, read without it (the unit tests ask from several threads while names are read and make
    // placeholders), so they are concurrent dictionaries
    private readonly System.Collections.Concurrent.ConcurrentDictionary<BossType, BossInfo> byId = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, BossInfo> byName = new(StringComparer.OrdinalIgnoreCase);
    private int nextId = FirstModId;

    // Rebuilt when a boss registers, so asking for them again and again (a setup is looked at every frame in a match)
    // costs nothing
    private BossInfo[] infos = [];
    private BossType[] ids = [];

    /// <summary>Every boss, the game's in its own order, then the mod bosses by name: the same in every run</summary>
    public IReadOnlyList<BossInfo> Infos => infos;

    /// <summary>The value of every boss, in the order of <see cref="Infos"/></summary>
    public BossType[] Ids => ids;

    /// <summary>The game's own bosses, in the game's order</summary>
    public BossType[] Vanilla { get; }

    public BossRegistry()
    {
        Vanilla = Enum.GetValues<BossType>();
        foreach (var boss in Vanilla) Add(new BossInfo(boss, boss.ToString(), boss, false, () => true, null, null, null));
        Rebuild();
    }

    /// <summary>
    /// Adds a mod boss. Never throws: a boss that can't be added comes back with what is wrong with it, and the others
    /// are not affected.
    /// </summary>
    /// <param name="available">Whether it can be picked now; null for always</param>
    public (BossInfo? Boss, string? Problem) Register(string? name, BossType host, Func<bool>? available = null,
        string? source = null, BossRating? rating = null, object? tag = null, Func<string?>? roundSetJson = null, int randomWeight = 1)
    {
        if (NameProblem(name) is { } problem) return (null, problem);
        if (HostProblem(host) is { } hostProblem) return (null, hostProblem);

        lock (gate)
        {
            name = name!.Trim();
            var id = (BossType) nextId;
            if (byName.TryGetValue(name, out var taken) && taken.IsPlaceholder)
            {
                // The name was read from a file before its boss registered: the boss is the one that was missing, under the
                // same value, so what was read with it is still its (#373)
                id = taken.Id;
                taken = null;
            }
            else if (taken == null)
            {
                nextId++;
            }

            if (taken != null)
            {
                return (null, taken.IsMod
                    ? $"the name {name} is already taken by the boss of {taken.Source ?? "another mod"}"
                    : $"the name {name} is one of the game's bosses");
            }

            var info = new BossInfo(id, name, host, true, available ?? (() => true), source,
                rating ?? BossRating.Average, tag, roundSetJson, Math.Clamp(randomWeight, 0, MaxRandomWeight));
            Add(info);
            Rebuild();
            return (info, null);
        }
    }

    /// <summary>
    /// The boss with the name, or a placeholder made for it when nobody has registered one (#373): used when a setup is read
    /// from a file or a code, so a boss whose mod isn't installed keeps its name and the setup is written back the way it
    /// was. A placeholder is a mod boss that is never available. Null when the name can't be a boss's.
    /// </summary>
    public BossInfo? Resolve(string? name)
    {
        name = name?.Trim();
        if (Info(name) is { } known) return known;
        if (NameProblem(name) != null) return null;

        lock (gate)
        {
            if (byName.TryGetValue(name!, out var made)) return made;
            var info = new BossInfo((BossType) nextId++, name!, BossType.Bloonarius, true, () => false, null, BossRating.Average, null,
                null, 0, true);
            Add(info);
            Rebuild();
            return info;
        }
    }

    /// <summary>Whether the boss is a name that was read and has no boss behind it (yet)</summary>
    public bool IsMissing(BossType boss) => byId.TryGetValue(boss, out var info) && info.IsPlaceholder;

    private void Add(BossInfo info)
    {
        byId[info.Id] = info;
        byName[info.Name] = info;
    }

    private void Rebuild()
    {
        var mods = byId.Values.Where(info => info.IsMod).OrderBy(info => info.Name, StringComparer.OrdinalIgnoreCase);
        infos = [..Vanilla.Select(boss => byId[boss]), ..mods];
        ids = infos.Select(info => info.Id).ToArray();
    }

    /// <summary>
    /// The game's bosses a mod boss can be made from. A list and not every boss the game has: CBC copies the host's tiers, and
    /// Diamondback's body is bloons of its own (DiamondbackHead1, DiamondbackMiddle1...), which stay the game's, so a boss that
    /// changed its body would change the game's Diamondback too. A boss the game gets later isn't known to work either. Adding
    /// one here breaks no boss; taking one away would.
    /// </summary>
    public static readonly IReadOnlyList<BossType> Hosts =
        [BossType.Bloonarius, BossType.Lych, BossType.Vortex, BossType.Dreadbloon, BossType.Phayze, BossType.Blastapopoulos];

    /// <summary>What is wrong with a boss's host, or null</summary>
    public static string? HostProblem(BossType host) =>
        Hosts.Contains(host) ? null : $"its host {host} can't be one, only {string.Join(", ", Hosts)} can";

    /// <summary>
    /// What is wrong with a boss's name, or null. A name goes into model ids ("LychElite3"), tier tokens
    /// ("Lych,TestBossElite@120/80") and share codes, so it is letters and digits, starts with a letter, doesn't end
    /// with a digit (the tier follows it) or with "Elite", and is not "Random" or a name the game's own models have.
    /// </summary>
    public static string? NameProblem(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) return "it has no name";
        if (name.Length > MaxNameLength) return $"the name {name} is longer than {MaxNameLength} letters";
        if (!IsAsciiLetter(name[0]) || !name.All(c => IsAsciiLetter(c) || IsAsciiDigit(c)))
        {
            return $"the name {name} must be letters and digits, starting with a letter";
        }

        if (IsAsciiDigit(name[^1])) return $"the name {name} must not end with a digit, the tier goes there";
        if (name.EndsWith("Elite", StringComparison.OrdinalIgnoreCase)) return $"the name {name} must not end with Elite";
        if (string.Equals(name, TierBossMath.Random, StringComparison.OrdinalIgnoreCase)) return $"{name} is not a name for a boss";
        // Its round set would be "default", the game's own round set (#420)
        if (string.Equals(name, DefaultRoundSet, StringComparison.OrdinalIgnoreCase)) return $"{name} is the name of the game's own round set";
        // The name in lower case is the name of the boss's round set, and the CHIMPS events' sets have theirs
        if (BossOptions.IsChimpsEventRoundSet(name.ToLowerInvariant())) return $"{name} is the name of a round set of CBC's own";
        // The boss's tier 1 would be the game's own Tombstone1, and CBC adds no model that is already there
        if (GameBloonNames.Contains(name)) return $"{name} is the name of one of the game's own bloons";
        return null;
    }

    /// <summary>
    /// The names before the tier in the bloons the game's bosses bring (BTD6 58.2), which a boss's own models would collide
    /// with; BossApiRegistrationTest checks that the list has all of them
    /// </summary>
    public static readonly IReadOnlySet<string> GameBloonNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "DiamondbackDiamondBloon", "DiamondbackHead", "DiamondbackMiddle", "DiamondbackTail", "DreadRockBloon",
        "DreadRockBloonStandard", "MiniLych", "Tombstone"
    };

    /// <summary>The name of the game's own round set, which a boss's round set (its name in lower case) must not take</summary>
    public const string DefaultRoundSet = "default";

    // The mod targets a framework without char.IsAscii...
    private static bool IsAsciiLetter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';

    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';

    public BossInfo? Info(BossType boss) => byId.GetValueOrDefault(boss);

    public BossInfo? Info(string? name) => name != null && byName.TryGetValue(name.Trim(), out var info) ? info : null;

    /// <summary>The boss with the name, any case; a number is not a name here</summary>
    public bool TryParse(string? name, out BossType boss)
    {
        var info = Info(name);
        boss = info?.Id ?? default;
        return info != null;
    }

    /// <summary>The boss's name, e.g. "Lych"; the game's own name for its bosses</summary>
    public string Name(BossType boss) => byId.TryGetValue(boss, out var info) ? info.Name : boss.ToString();

    public BossType Host(BossType boss) => byId.TryGetValue(boss, out var info) ? info.Host : boss;

    /// <summary>The name of the game boss the mod boss called <paramref name="name"/> is made from, or null for any other name</summary>
    public string? HostNameOf(string? name) => Info(name) is {IsMod: true} info ? Name(info.Host) : null;

    public bool IsMod(BossType boss) => byId.TryGetValue(boss, out var info) && info.IsMod;

    public bool IsKnown(BossType boss) => byId.ContainsKey(boss);

    /// <summary>Whether the boss can be played now. A boss whose check throws can't.</summary>
    public bool IsAvailable(BossType boss)
    {
        if (!byId.TryGetValue(boss, out var info)) return false;
        try
        {
            return info.IsAvailable();
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>The bosses that can be picked and played now, in the order of <see cref="Infos"/></summary>
    public BossType[] Available() => ids.Where(IsAvailable).ToArray();

    /// <summary>
    /// What Random draws a boss from: the bosses that can be played, each as many times as its weight, so a plain pick
    /// from it is the weighted one. The game's bosses weigh 1. Only for drawing: lists the player picks from have each
    /// boss once (<see cref="Available"/>).
    /// </summary>
    public BossType[] RandomPool() =>
        ids.Where(IsAvailable).SelectMany(id => Enumerable.Repeat(id, byId[id].RandomWeight)).ToArray();

    /// <summary>The mod boss's own round set as JSON, or null when it has none or can't give it</summary>
    public string? RoundSetJsonOf(BossType boss)
    {
        if (!byId.TryGetValue(boss, out var info) || !info.IsMod || info.RoundSetJson == null) return null;
        try
        {
            return info.RoundSetJson();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The mod boss whose own round set is called <paramref name="name"/> (its name in lower case), if it has one</summary>
    public BossInfo? BossWithRoundSet(string? name)
    {
        if (name == null || !byName.TryGetValue(name, out var info) || !info.IsMod || info.Name.ToLowerInvariant() != name) return null;
        return RoundSetJsonOf(info.Id) != null ? info : null;
    }

    /// <summary>
    /// The boss, Elite and tier a model id stands for, e.g. "TestBossElite3": the whole name has to match, so a boss
    /// called "Lyc" doesn't claim "Lych3". Null for anything else, the bosses' helper bloons included.
    /// </summary>
    public (BossInfo Boss, bool Elite, int Tier)? ParseModelId(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var end = id.Length;
        while (end > 0 && IsAsciiDigit(id[end - 1])) end--;
        if (end == id.Length || end == 0 || !int.TryParse(id.AsSpan(end), out var tier) || tier < 1) return null;

        var name = id[..end];
        var elite = name.EndsWith("Elite", StringComparison.Ordinal);
        if (elite) name = name[..^"Elite".Length];
        return byName.TryGetValue(name, out var info) && info.Name == name ? (info, elite, tier) : null;
    }

    /// <summary>
    /// What is wrong with the bloons the bosses of a match say are theirs (#402), as messages for the log, each with a key
    /// so it is logged once: an id is matched exactly for every bloon that has it, so one that doesn't start with the boss's
    /// name may be a bloon of the game's, one that is a boss's tier takes that boss's leaks, and one that two bosses list is
    /// asked of one of them only
    /// </summary>
    public IReadOnlyList<(string Key, string Message)> OwnedIdProblems(
        IReadOnlyList<(string Boss, IReadOnlyCollection<string> Ids)> bosses)
    {
        var problems = new List<(string, string)>();
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (boss, ids) in bosses)
        {
            foreach (var id in ids)
            {
                var key = $"{boss}/OwnedBloonIds/{id}";
                if (string.IsNullOrEmpty(id))
                {
                    problems.Add((key, $"The boss {boss} lists an empty id in OwnedBloonIds"));
                    continue;
                }

                if (ParseModelId(id) != null)
                {
                    problems.Add((key, $"The boss {boss} lists {id} in OwnedBloonIds, which is a tier of a boss"));
                }
                else if (!id.StartsWith(boss, StringComparison.Ordinal))
                {
                    problems.Add((key, $"The boss {boss} lists {id} in OwnedBloonIds: it takes every bloon with that id, " +
                                       "also one that isn't its own. Start the ids of your bloons with the boss's name."));
                }

                if (owners.TryGetValue(id, out var other))
                {
                    problems.Add(($"{key}/{other}", $"The bosses {other} and {boss} both list {id} in OwnedBloonIds: " +
                                                    "only the one on the map, or the last there, is asked when it leaks"));
                }
                else
                {
                    owners[id] = boss;
                }
            }
        }

        return problems;
    }
}
