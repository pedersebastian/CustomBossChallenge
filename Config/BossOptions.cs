using System.Linq;
using Il2CppAssets.Scripts.Data.Boss;
using Newtonsoft.Json;

namespace CustomBossChallenge.Config;

/// <summary>
/// The boss specific part of a Boss Creator setup. Everything else (map, rules, bloon and boss multipliers, towers)
/// lives in the Challenge Editor's DailyChallengeModel.
/// </summary>
public sealed record BossOptions
{
    public BossType Boss { get; init; } = BossType.Bloonarius;
    public bool Elite { get; init; }

    public SkullMode SkullMode { get; init; } = SkullMode.Vanilla;
    public int SkullCount { get; init; } = SkullMath.DefaultCount;
    public string CustomSkulls { get; init; } = SkullMath.DefaultCustom;

    /// <summary>Number of boss tiers, 1-10. Tiers above 5 are stronger copies of tier 5.</summary>
    public int Tiers { get; init; } = TierMath.VanillaTiers;

    /// <summary>How much faster each tier is than the one before it, in percent on top of the game's own step</summary>
    public int SpeedPerTier { get; init; }

    /// <summary>
    /// How much more health each tier has than the one before it, in percent on top of the game's own step. Tiers
    /// above 5 have no step of their own; there the game's step is <see cref="TierMath.ExtraTierStep"/>.
    /// </summary>
    public int HealthPerTier { get; init; }

    /// <summary>
    /// Setups and codes from before 2.3 stored the health of tiers above 5 here, in percent of the tier before it.
    /// <see cref="Sanitized"/> turns it into <see cref="HealthPerTier"/>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? ExtraTierHealth { get; init; }

    /// <summary>Comma separated rounds the tiers spawn on, or null for the defaults (40, 60, 80, ...)</summary>
    public string? SpawnRounds { get; init; }

    /// <summary>
    /// The boss of each tier when "Different boss per tier" is on, or null when every tier has <see cref="Boss"/>.
    /// A comma separated token per tier, like "Lych,,RandomElite"; see <see cref="TierBossMath"/>.
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? TierBosses { get; init; }

    /// <summary>Whether the tiers can have different bosses</summary>
    [JsonIgnore]
    public bool Mixed => TierBosses != null;

    /// <summary>
    /// The tiers that were Random before <see cref="ResolveRandom"/> picked their bosses, like "2,5", or null. The game
    /// keeps those bosses a secret until they arrive.
    /// <br/>
    /// A code with the bosses a game picked (#270) keeps it too, so the Boss Creator shows those tiers as Random while
    /// Play keeps their bosses. Picking another boss for such a tier forgets it (<see cref="WithoutRandomMark"/>).
    /// </summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? RandomTiers { get; init; }

    /// <summary>Whether the game picked the boss of <paramref name="tier"/> at random when it started</summary>
    public bool WasRandom(int tier) => System.Array.IndexOf(TierBossMath.ParseTierList(RandomTiers), tier) >= 0;

    /// <summary>
    /// Whether the boss of <paramref name="tier"/> is still a secret once the bosses up to
    /// <paramref name="arrivedTier"/> have arrived: the game picked it at random and it hasn't arrived yet (#270, #283)
    /// </summary>
    public bool IsSecret(int tier, int arrivedTier) => tier > arrivedTier && WasRandom(tier);

    /// <summary>
    /// These options as the player sees them before the game: a tier whose boss a game picked at random is Random again,
    /// with its Elite, speed, health and skulls, so nothing shown gives the boss away (#270). The website shows codes
    /// the same way (hideRandomPicks).
    /// </summary>
    public BossOptions WithRandomPicksHidden() => !Mixed || RandomTiers == null
        ? this
        : this with
        {
            TierBosses = TierBossMath.ParseTierList(RandomTiers).Aggregate(TierBosses,
                (list, tier) => TierBossMath.With(list, tier, TierBossMath.Entry(list, tier) with {Boss = TierBossMath.Random})),
            RandomTiers = null
        };

    /// <summary>These options without the mark that <paramref name="tier"/>'s boss was picked at random</summary>
    public BossOptions WithoutRandomMark(int tier) =>
        WasRandom(tier) ? this with {RandomTiers = TierBossMath.WithoutTier(RandomTiers, tier)} : this;

    /// <summary>
    /// The boss events' own rounds instead of the default ones (#80), moved to the tiers' Spawn Rounds. In Advanced
    /// Mode (#84) the rounds follow the first tier's boss, and every tier arrives on the round made for its own boss.
    /// <br/>
    /// Off here, which share codes and the setup files compare with, so the ones written before #251 keep their
    /// rounds. A new setup has it on: <see cref="NewSetup"/>.
    /// </summary>
    public bool BossEventRounds { get; init; }

    /// <summary>
    /// What a new setup starts with (#251): the defaults, with Boss Event Rounds on, as the boss events' rounds are
    /// made for boss games. For the Boss Creator's first visit, Reset Boss Options, a reset of the option and Random.
    /// </summary>
    public static BossOptions NewSetup => new() {BossEventRounds = true};

    /// <summary>
    /// Which CHIMPS boss events' rounds Boss Event Rounds play in CHIMPS. Left out of saves and codes when it is the
    /// default, so the defaults the website knows stay the same.
    /// </summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
    public ChimpsRounds ChimpsRounds { get; init; }

    /// <summary>Whether the game is played with the boss events' own rounds, in Standard and in Advanced Mode</summary>
    [JsonIgnore]
    public bool UsesBossEventRounds => BossEventRounds;

    /// <summary>
    /// Whether a game in <paramref name="mode"/> is played with the boss events' own rounds: never in a mode with
    /// random rounds of its own (<see cref="HasRandomRounds"/>), whatever <see cref="BossEventRounds"/> says
    /// </summary>
    public bool UsesBossEventRoundsIn(string? mode) => UsesBossEventRounds && !HasRandomRounds(mode);

    /// <summary>The game mode of Apopalypse in the game's challenge models</summary>
    public const string ApopalypseMode = "Apopalypse";

    /// <summary>
    /// Whether <paramref name="mode"/> plays random rounds of its own instead of a round set (#354). The game's
    /// Apopalypse makes its rounds as it goes (its spawner's round manager is a FreeplayRoundManager); a round set
    /// merged into the match would turn that off and play the default rounds, so Boss Event Rounds stay out of it.
    /// </summary>
    public static bool HasRandomRounds(string? mode) => mode == ApopalypseMode;

    /// <summary>
    /// The round set the game merges over the default rounds with Boss Event Rounds: the first tier's boss's
    /// </summary>
    [JsonIgnore]
    public string BaseEventRoundSet => BossEventRoundSet(BossOf(1).Boss);

    /// <summary>
    /// The name of a boss's own round set, the same for Elite: in the game's mergeable round sets for the game's bosses,
    /// e.g. "bloonarius". A mod boss with a round set of its own (<c>ModCustomBoss.RoundSetJson</c>) has it under its
    /// name in lower case, which the game doesn't have: <see cref="IsModRoundSet"/>. One without plays its host's.
    /// </summary>
    public static string BossEventRoundSet(BossType boss)
    {
        var name = BossList.Name(boss).ToLowerInvariant();
        if (!BossList.IsModBoss(boss) || BossRegistry.Default.BossWithRoundSet(name) != null) return name;
        return BossList.Name(BossList.Host(boss)).ToLowerInvariant();
    }

    /// <summary>
    /// Whether <paramref name="name"/> is a round set the mod brings itself, which the game can't merge: the CHIMPS
    /// boss events' and a mod boss's own
    /// </summary>
    public static bool IsModRoundSet(string? name) => IsChimpsEventRoundSet(name) || BossRegistry.Default.BossWithRoundSet(name) != null;

    /// <summary>The game mode of CHIMPS in the game's challenge models</summary>
    public const string ChimpsMode = "Clicks";

    /// <summary>
    /// The round set of the newest CHIMPS boss event, Diamondback8 (October 2026), for any boss. The game doesn't have
    /// it, the mod brings its own copy (<see cref="ChimpsRoundSet"/>).
    /// </summary>
    public const string ChimpsBossRoundSet = "chimpsboss";

    /// <summary>
    /// The round set of the earlier CHIMPS boss events, Bloonarius55 (2024) and Dreadbloon32New (2025), for any boss
    /// (#139). The game doesn't have it either.
    /// </summary>
    public const string ChimpsBloonariusRoundSet = "chimpsbloonarius";

    /// <summary>
    /// The round set of the CHIMPS boss events <paramref name="chimps"/> picks, or null for the boss's own event rounds
    /// (<see cref="ChimpsRounds.Own"/>)
    /// </summary>
    public static string? ChimpsEventRoundSet(ChimpsRounds chimps) => chimps switch
    {
        ChimpsRounds.Own => null,
        ChimpsRounds.Earlier => ChimpsBloonariusRoundSet,
        _ => ChimpsBossRoundSet
    };

    /// <summary>Whether <paramref name="name"/> is one of the CHIMPS boss events' round sets</summary>
    public static bool IsChimpsEventRoundSet(string? name) => name is ChimpsBossRoundSet or ChimpsBloonariusRoundSet;

    /// <summary>
    /// The event round set a tier with <paramref name="boss"/> plays in <paramref name="mode"/>: the CHIMPS events'
    /// set <paramref name="chimps"/> picks in CHIMPS, the boss's own set in every other mode and in CHIMPS with
    /// <see cref="ChimpsRounds.Own"/>
    /// </summary>
    public static string EventRoundSet(BossType boss, string? mode, ChimpsRounds chimps = ChimpsRounds.Newest) =>
        (mode == ChimpsMode ? ChimpsEventRoundSet(chimps) : null) ?? BossEventRoundSet(boss);

    /// <summary>The event round set <paramref name="tier"/> plays in <paramref name="mode"/></summary>
    public string EventRoundSetIn(int tier, string? mode) => EventRoundSet(BossOf(tier).Boss, mode, ChimpsRounds);

    /// <summary>The event round set the match plays in <paramref name="mode"/>, from the first tier's boss</summary>
    public string BaseEventRoundSetIn(string? mode) => EventRoundSetIn(1, mode);

    /// <summary>
    /// The skull thresholds (0-1, descending) these options ask for, or null to keep the vanilla skulls
    /// </summary>
    [JsonIgnore]
    public float[]? SkullPercents => SkullMath.Percents(SkullMode, SkullCount, CustomSkulls);

    /// <summary>
    /// The round each tier spawns on, always exactly <see cref="Tiers"/> ascending rounds
    /// </summary>
    [JsonIgnore]
    public int[] EffectiveSpawnRounds => TierMath.SpawnRounds(Tiers, SpawnRounds);

    /// <summary>
    /// The spawn rounds the way the game counts them: rounds start at 0 there, so round 40 is 39
    /// </summary>
    [JsonIgnore]
    public int[] GameSpawnRounds => TierMath.ToGameRounds(EffectiveSpawnRounds);

    /// <summary>
    /// A copy with every value in the range the Boss Creator allows, for options read from a file
    /// </summary>
    public BossOptions Sanitized()
    {
        var defaults = new BossOptions();
        return this with
        {
            Boss = BossList.IsKnown(Boss) ? Boss : defaults.Boss,
            SkullMode = System.Enum.IsDefined(SkullMode) ? SkullMode : defaults.SkullMode,
            ChimpsRounds = System.Enum.IsDefined(ChimpsRounds) ? ChimpsRounds : defaults.ChimpsRounds,
            SkullCount = System.Math.Clamp(SkullCount, 0, SkullMath.MaxSkulls),
            CustomSkulls = SkullMath.NormalizeCustom(CustomSkulls, defaults.CustomSkulls),
            Tiers = TierMath.ClampTiers(Tiers),
            SpeedPerTier = TierMath.ClampSpeedPerTier(SpeedPerTier),
            HealthPerTier = TierMath.ClampHealthPerTier(ExtraTierHealth is { } legacy && HealthPerTier == 0
                ? TierMath.HealthPerTierFromExtraTierHealth(legacy)
                : HealthPerTier),
            ExtraTierHealth = null,
            SpawnRounds = TierMath.NormalizeRounds(SpawnRounds),
            TierBosses = TierBossMath.Normalize(TierBosses),
            RandomTiers = SanitizedRandomTiers()
        };
    }

    /// <summary>
    /// <see cref="RandomTiers"/> in order without duplicates and tiers past <see cref="Tiers"/>, or null in Standard
    /// Mode or when none are left
    /// </summary>
    private string? SanitizedRandomTiers()
    {
        if (TierBossMath.Normalize(TierBosses) == null) return null;
        var tiers = TierMath.ClampTiers(Tiers);
        var random = TierBossMath.ParseTierList(RandomTiers).Where(tier => tier <= tiers).Distinct().OrderBy(tier => tier)
            .ToArray();
        return random.Length > 0 ? string.Join(",", random) : null;
    }

    /// <summary>
    /// A copy for options read from a share code: <see cref="Sanitized"/>. Only codes with the bosses a game picked
    /// (version 7, #270) keep <see cref="RandomTiers"/>; older versions never wrote it and their readers drop it (#236),
    /// so a code means the same setup in every version that reads it. The website reads codes the same way.
    /// </summary>
    /// <param name="keepRandomTiers">Whether the code's version holds <see cref="RandomTiers"/></param>
    public BossOptions SanitizedFromCode(bool keepRandomTiers = false) =>
        (keepRandomTiers ? this : this with {RandomTiers = null}).Sanitized();

    /// <summary>
    /// What the given tier was set to: the setup's boss, a boss of its own, or Random
    /// </summary>
    public TierBoss EntryOf(int tier) => Mixed ? TierBossMath.Entry(TierBosses, tier) : TierBoss.Follows;

    /// <summary>
    /// The boss and Elite of the given tier. A Random tier has the setup's boss here; games always start with
    /// <see cref="ResolveRandom"/>'s options, which have no Random tiers left.
    /// </summary>
    public (BossType Boss, bool Elite) BossOf(int tier)
    {
        var entry = EntryOf(tier);
        if (entry.FollowsSetup || entry.IsRandom || !BossList.TryParse(entry.Boss, out var boss))
        {
            return (Boss, Elite);
        }

        return (boss, entry.Elite);
    }

    /// <summary>
    /// A tier's own speed and health compared with the normal game, in Advanced Mode in place of Boss Speed and Boss
    /// Health; 1 without a boss per tier
    /// </summary>
    public double TierSpeedFactor(int tier) => EntryOf(tier).SpeedFactor;

    public double TierHealthFactor(int tier) => EntryOf(tier).HealthFactor;

    /// <summary>
    /// The skull thresholds (0-1, descending) the given tier asks for, or null to keep its boss's own: in Advanced Mode
    /// the tier's own skulls, and <see cref="SkullPercents"/> for a tier that keeps Vanilla
    /// </summary>
    public float[]? TierSkullPercents(int tier) => EntryOf(tier).SkullPercents ?? SkullPercents;

    /// <summary>
    /// Whether the setup has a boss a mod added (#363) for itself or one of its tiers, which only
    /// plays when that boss is on (<see cref="BossList.IsAvailable"/>)
    /// </summary>
    [JsonIgnore]
    public bool UsesModBoss =>
        BossList.IsModBoss(Boss) || Enumerable.Range(1, TierMath.ClampTiers(Tiers)).Any(tier => BossList.IsModBoss(BossOf(tier).Boss));

    /// <summary>
    /// Whether the boss plays a tier: as the boss of a tier, or as the setup's boss for a tier that follows it or is
    /// Random. A setup's boss that every tier replaces plays nothing, and its hooks aren't called (#423).
    /// </summary>
    public bool Uses(BossType boss) => Enumerable.Range(1, TierMath.ClampTiers(Tiers)).Any(tier => BossOf(tier).Boss == boss);

    /// <summary>Whether a tier will get a random boss when the game starts</summary>
    [JsonIgnore]
    public bool HasRandom => Mixed && TierBossMath.HasRandom(TierBosses, Tiers);

    /// <summary>
    /// These options with a concrete boss for every tier: Random tiers get a boss picked by <paramref name="random"/>,
    /// and <see cref="RandomTiers"/> remembers which they were, along with the tiers it already had: bosses a code kept
    /// from an earlier game (#270). Options without different bosses per tier come back as they are.
    /// </summary>
    /// <param name="accepts">Whether a setup can be played: a boss it turns down is left out of the draw (#405)</param>
    public BossOptions ResolveRandom(System.Random random, System.Func<BossOptions, bool>? accepts = null) => Mixed
        ? this with
        {
            TierBosses = TierBossMath.Resolve(TierBosses, BossList.Name(Boss), Elite, Tiers, random.Next,
                accepts: accepts == null ? null : list => accepts(this with {TierBosses = list})),
            RandomTiers = TierBossMath.MergeTierLists(RandomTiers, TierBossMath.RandomTiers(TierBosses, Tiers))
        }
        : this;

    /// <summary>
    /// The bloon id of the boss at the given tier, e.g. "VortexElite3"
    /// </summary>
    public string BossId(int tier)
    {
        var (boss, elite) = BossOf(tier);
        return BossIdOf(boss, elite, tier);
    }

    /// <summary>
    /// The id of the game's own model the given tier is made from: the tier itself up to tier 5, and tier 5 of the
    /// tier's boss above that
    /// </summary>
    public string SourceId(int tier)
    {
        var (boss, elite) = BossOf(tier);
        return BossIdOf(boss, elite, System.Math.Min(tier, TierMath.VanillaTiers));
    }

    /// <summary>
    /// The bloon id of a boss at the given tier, e.g. "VortexElite3"
    /// </summary>
    public static string BossIdOf(BossType boss, bool elite, int tier) => $"{BossList.Name(boss)}{(elite ? "Elite" : "")}{tier}";
}

/// <summary>
/// The round sets Boss Event Rounds can play in CHIMPS (#139): one of the CHIMPS boss events', or the boss's own. New
/// values go at the end, so the numbers in saves and codes keep their meaning.
/// </summary>
public enum ChimpsRounds
{
    /// <summary>The newest CHIMPS boss event's rounds, "chimpsboss" (Diamondback, 2026)</summary>
    Newest,

    /// <summary>The earlier CHIMPS boss events' rounds, "chimpsbloonarius" (Bloonarius 2024, Dreadbloon 2025)</summary>
    Earlier,

    /// <summary>
    /// The boss's own event rounds, as in the other modes and in CHIMPS before 2.11; in Advanced Mode every tier gets the
    /// round made for its own boss
    /// </summary>
    Own
}
