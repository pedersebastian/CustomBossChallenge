using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CustomBossChallenge.Config;

/// <summary>
/// Pure helpers for boss tiers and the rounds they spawn on
/// </summary>
public static class TierMath
{
    public const int VanillaTiers = 5;
    public const int MinTiers = 1;
    public const int MaxTiers = 10;
    public const int FirstSpawnRound = 40;
    public const int RoundsBetweenTiers = 20;
    public const int MaxRound = 1000;
    public const int MaxFirstSpawnRound = 200;
    public const int MaxRoundsBetweenTiers = 50;
    public const int MinSpeedPerTier = -10;
    public const int MaxSpeedPerTier = 50;
    public const int MinHealthPerTier = -10;
    public const int MaxHealthPerTier = 200;
    public const int PerTierStep = 5;

    /// <summary>
    /// The game only has tiers 1-5; each tier above that has this much more health than the one before it
    /// </summary>
    public const double ExtraTierStep = 1.5;

    /// <summary>
    /// No tier gets more than this much faster than the game makes it, however many tiers there are
    /// </summary>
    public const double MaxSpeedFactor = 5;

    /// <summary>
    /// Later tiers never drop below this share of the game's speed or health, however low the setting
    /// </summary>
    public const double MinPerTierFactor = 0.1;

    /// <summary>
    /// The most health a boss can have in a game. Boss models store health as an int that the game multiplies by Boss
    /// Health (through a float) when the match starts; above about 2.147 billion the boss gets 1 health or less.
    /// BossHealthLimitTest checks that this much still works.
    /// </summary>
    public const int MaxGameHealth = 2_000_000_000;

    /// <summary>
    /// The most health a boss model can have so that Boss Health doesn't take it past <see cref="MaxGameHealth"/>
    /// </summary>
    public static int MaxModelHealth(double bossHealth) =>
        (int) Math.Floor(MaxGameHealth / Math.Max(bossHealth, 1));

    /// <summary>
    /// The tier in a boss bloon id like "VortexElite7", or 0 if it has none
    /// </summary>
    public static int TierOf(string? bossId)
    {
        if (string.IsNullOrEmpty(bossId)) return 0;
        var digits = new string(bossId.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
        return int.TryParse(digits, out var tier) ? tier : 0;
    }

    /// <summary>
    /// The vanilla spawn rounds 40, 60, 80, 100, 120, continued every 20 rounds
    /// </summary>
    public static int[] DefaultSpawnRounds(int tiers) =>
        Enumerable.Range(0, ClampTiers(tiers)).Select(i => FirstSpawnRound + i * RoundsBetweenTiers).ToArray();

    public static int ClampTiers(int tiers) => Math.Clamp(tiers, MinTiers, MaxTiers);

    /// <summary>
    /// Exactly <paramref name="tiers"/> strictly ascending spawn rounds. Values from <paramref name="custom"/> are used
    /// where valid; missing ones continue 20 rounds after the previous tier.
    /// </summary>
    public static int[] SpawnRounds(int tiers, string? custom)
    {
        tiers = ClampTiers(tiers);
        var given = ParseRounds(custom);
        var result = new int[tiers];
        for (var i = 0; i < tiers; i++)
        {
            var previous = i == 0 ? 0 : result[i - 1];
            var value = i < given.Count ? given[i] : i == 0 ? FirstSpawnRound : previous + RoundsBetweenTiers;
            // Leave a round for every later tier below the cap, so no two tiers share a round
            var latest = MaxRound - (tiers - 1 - i);
            result[i] = Math.Min(Math.Max(value, previous + 1), latest);
        }

        return result;
    }

    /// <summary>
    /// Positive whole numbers from a list like "40, 60;80", in the given order
    /// </summary>
    public static List<int> ParseRounds(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? new List<int>()
            : text.Split(new[] {',', ';', ' '}, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => StrictNumber.TryInt(s.Trim(), out var r) ? r : 0)
                .Where(r => r > 0)
                .ToList();

    /// <summary>
    /// Converts rounds as the player sees them (starting at 1) into the game's internal rounds (starting at 0)
    /// </summary>
    public static int[] ToGameRounds(IEnumerable<int> rounds) => rounds.Select(r => Math.Max(r - 1, 0)).ToArray();

    public static string FormatRounds(IEnumerable<int> rounds) => string.Join(", ", rounds);

    /// <summary>
    /// Spawn Rounds as they are kept: the first <see cref="MaxTiers"/> rounds of the text, the only ones any number of
    /// tiers uses, or null when it has none, which plays the defaults. A hand-made code could otherwise keep almost
    /// 1 MB of text here, in every file and code the setup goes into (#182). Gives the same rounds for every number of
    /// tiers as the text itself, and is still the text format older versions read.
    /// </summary>
    public static string? NormalizeRounds(string? text) =>
        ParseRounds(text) is {Count: > 0} rounds ? FormatRounds(rounds.Take(MaxTiers)) : null;

    /// <summary>
    /// Spawn rounds for every possible tier that start at <paramref name="first"/> and come every
    /// <paramref name="gap"/> rounds, so changing the tier count later keeps the spacing
    /// </summary>
    public static string EvenRounds(int first, int gap) =>
        FormatRounds(Enumerable.Range(0, MaxTiers).Select(i => first + i * Math.Max(gap, 1)));

    /// <summary>
    /// The first round and the rounds between the first two tiers, or <paramref name="gap"/> with a single tier
    /// </summary>
    public static (int First, int Gap) FirstAndGap(int[] rounds, int gap) =>
        (rounds.Length > 0 ? rounds[0] : FirstSpawnRound, rounds.Length > 1 ? rounds[1] - rounds[0] : gap);

    /// <summary>
    /// The tier that had to be defeated on <paramref name="round"/> and how many rounds it had before the next tier
    /// arrived, for telling the player why they ran out of time
    /// </summary>
    public static (int Tier, int Rounds) TimeLimit(int[] rounds, int round)
    {
        var ends = WithEndRound(rounds);
        var tier = Math.Clamp(rounds.Count(r => r <= round), 1, rounds.Length);
        return (tier, ends[tier] - ends[tier - 1]);
    }

    /// <summary>
    /// The round the tier being played on <paramref name="round"/> arrived on, where Retry From Checkpoint goes back to
    /// </summary>
    public static int CheckpointRound(int[] rounds, int round) =>
        rounds.Length == 0 ? FirstSpawnRound : rounds[TimeLimit(rounds, round).Tier - 1];

    /// <summary>
    /// The snapshot in <paramref name="saved"/> that Retry From Checkpoint goes back to from <paramref name="lostRound"/>, or
    /// null: the one for the round the tier arrived on, or the last one before it. In Apopalypse, where rounds overlap, the
    /// tier's round can end before the one ahead of it, and then no snapshot was ever taken for it. The lost round itself is
    /// what Retry Last Round goes back to.
    /// </summary>
    public static int? CheckpointSnapshot(int[] spawnRounds, int lostRound, IReadOnlyCollection<int> saved)
    {
        var round = CheckpointRound(spawnRounds, lostRound);
        if (!saved.Contains(round))
        {
            var before = saved.Where(r => r < round && r <= lostRound).ToList();
            if (before.Count == 0) return null;
            round = before.Max();
        }

        return round == lostRound ? null : round;
    }

    /// <summary>
    /// Whether the snapshot taken for <paramref name="round"/> is still needed once <paramref name="latest"/> was
    /// taken: only the latest round and the rounds tiers arrive on can ever be retried or continued, and the last round
    /// before a tier's own when that one was passed without a snapshot (<see cref="CheckpointSnapshot"/>)
    /// </summary>
    public static bool KeepSnapshot(int[] spawnRounds, int latest, int round, IReadOnlyCollection<int> saved) =>
        round == latest || spawnRounds.Contains(round) ||
        spawnRounds.Any(spawn => round < spawn && spawn < latest && !saved.Contains(spawn) && !saved.Any(r => r > round && r < spawn));

    /// <summary>
    /// Whether every tier, the last one included, has the same number of rounds before time runs out
    /// </summary>
    public static bool EvenlySpaced(int[] rounds)
    {
        var ends = WithEndRound(rounds);
        return ends.Zip(ends.Skip(1), (a, b) => b - a).Distinct().Count() <= 1;
    }

    /// <summary>
    /// The round the game ends on: the last tier always gets <see cref="RoundsBetweenTiers"/> rounds, like the
    /// weekly events
    /// </summary>
    public static int EndRound(int[] rounds) => (rounds.Length > 0 ? rounds[^1] : FirstSpawnRound) + RoundsBetweenTiers;

    /// <summary>
    /// The round a game starts on, as the player counts rounds: the challenge's own, or with the default (-1) that of the
    /// game mode or the difficulty, as DailyChallengeModel.GetDefaultStartRound gives it (DefaultStartRoundTest compares
    /// them). The website has the same rounds.
    /// </summary>
    public static int StartRound(int round, string? mode, string? difficulty) => round >= 1 ? round : mode switch
    {
        "Deflation" => 31,
        BossOptions.ChimpsMode or "Impoppable" => 6,
        _ => difficulty == "Hard" ? 3 : 1
    };

    /// <summary>
    /// Whether a game that starts on <paramref name="startRound"/> (from <see cref="StartRound"/>)
    /// would skip the first tier. Starting on the first tier's round itself is fine: the boss comes on the round the
    /// game starts on, as in the Diamondback 6 event (#232).
    /// </summary>
    public static bool SkipsFirstTier(int startRound, int[] spawnRounds) =>
        startRound > (spawnRounds.Length > 0 ? spawnRounds[0] : FirstSpawnRound);

    /// <summary>
    /// The tier the game skipped, to be spawned now, or null. The game spawns a tier only as its own round starts;
    /// in Apopalypse, which starts a round without waiting for the last one to end, that round can start while the
    /// tier before is still on the map, and the tier never came (#354). Only a tier after a defeated one counts: a game
    /// started after the first tier's round is left as it is.
    /// </summary>
    /// <param name="spawnRounds">The tiers' rounds, as the player counts rounds</param>
    /// <param name="currentTier">The last tier spawned, 0 before the first</param>
    /// <param name="defeatedTiers">The tiers defeated so far</param>
    /// <param name="spawnedRound">The round being sent, as the player counts rounds</param>
    /// <param name="bossOnMap">Whether a boss is on the map, alive or dying</param>
    public static int? MissedTier(int[] spawnRounds, int currentTier, int defeatedTiers, int spawnedRound, bool bossOnMap)
    {
        var next = currentTier + 1;
        if (bossOnMap || defeatedTiers < 1 || defeatedTiers != currentTier || next > spawnRounds.Length) return null;
        return spawnedRound >= spawnRounds[next - 1] ? next : null;
    }

    private static int[] WithEndRound(int[] rounds) => rounds.Append(EndRound(rounds)).ToArray();

    /// <summary>
    /// How much faster a tier is than the game makes it: <paramref name="percentPerTier"/> of its speed added for
    /// every tier after the first, so +20 % gives tier 3 ×1.4. At most <see cref="MaxSpeedFactor"/>.
    /// </summary>
    public static double SpeedFactor(int tier, int percentPerTier) =>
        Math.Min(PerTierFactor(tier, percentPerTier), MaxSpeedFactor);

    /// <summary>
    /// How much more health a tier has than the game would give it: <paramref name="percentPerTier"/> of its health
    /// added for every tier after the first, so +100 % gives tier 5 ×5
    /// </summary>
    public static double HealthFactor(int tier, int percentPerTier) => PerTierFactor(tier, percentPerTier);

    /// <summary>
    /// 1 + percent × (tier - 1), never below <see cref="MinPerTierFactor"/>
    /// </summary>
    private static double PerTierFactor(int tier, int percentPerTier) =>
        Math.Max(1 + percentPerTier / 100.0 * Math.Max(tier - 1, 0), MinPerTierFactor);

    /// <summary>
    /// Health of a tier relative to the game's tier of the same number, or to tier 5 above that: tiers above 5 get
    /// <see cref="ExtraTierStep"/> per tier, like the game's own steps
    /// </summary>
    public static double ExtraTierFactor(int tier) => tier <= VanillaTiers ? 1 : Math.Pow(ExtraTierStep, tier - VanillaTiers);

    /// <summary>
    /// How many strong bloons (like Bloonarius's BADs) a boss's strongest attack spawns on <paramref name="tier"/>
    /// (#467): tiers above 5 spawn one and a half more per tier than tier 5 does, rounded up
    /// </summary>
    public static int StrongSpawnCount(int tier5Count, int tier) =>
        tier <= VanillaTiers ? tier5Count : (int) Math.Round(tier5Count + 1.5 * (tier - VanillaTiers), MidpointRounding.AwayFromZero);

    /// <summary>
    /// How many bloons a boss's other attacks spawn on <paramref name="tier"/> (#467): half of tier 5's
    /// count more for each tier above it
    /// </summary>
    public static int WeakSpawnCount(int tier5Count, int tier) =>
        tier <= VanillaTiers ? tier5Count : (int) Math.Round(tier5Count * (1 + 0.5 * (tier - VanillaTiers)), MidpointRounding.AwayFromZero);

    /// <summary>
    /// <paramref name="tier5Value"/> plus <paramref name="perTier"/> for each tier above 5 (#467), like the game's own
    /// steps from tier to tier. Never goes below <paramref name="min"/> or above <paramref name="max"/>.
    /// </summary>
    public static double StepAbove5(double tier5Value, double perTier, int tier, double min = double.MinValue, double max = double.MaxValue) =>
        tier <= VanillaTiers ? tier5Value : Math.Clamp(tier5Value + perTier * (tier - VanillaTiers), min, max);

    /// <summary>
    /// <paramref name="tier5Value"/> times <paramref name="factorPerTier"/> for each tier above 5 (#467). Never goes
    /// below <paramref name="min"/> or above <paramref name="max"/>.
    /// </summary>
    public static double GrowAbove5(double tier5Value, double factorPerTier, int tier, double min = double.MinValue, double max = double.MaxValue) =>
        tier <= VanillaTiers ? tier5Value : Math.Clamp(tier5Value * Math.Pow(factorPerTier, tier - VanillaTiers), min, max);

    public static int ClampSpeedPerTier(int percent) => Math.Clamp(percent, MinSpeedPerTier, MaxSpeedPerTier);

    public static int ClampHealthPerTier(int percent) => Math.Clamp(percent, MinHealthPerTier, MaxHealthPerTier);

    /// <summary>
    /// The Health per tier that gives tier 6 the health the old Extra Tier Health setting gave it, rounded to the
    /// slider's step. Tiers 2-5 now get it too, which the old setting didn't do.
    /// </summary>
    public static int HealthPerTierFromExtraTierHealth(int extraTierHealth)
    {
        // Tier 6 used to be tier 5 x Extra Tier Health; now it is tier 5 x 1.5 x (1 + 5 x Health per tier)
        var percent = (extraTierHealth / (ExtraTierStep * 100) - 1) / VanillaTiers * 100;
        return ClampHealthPerTier((int) Math.Round(percent / PerTierStep) * PerTierStep);
    }

    /// <summary>
    /// <paramref name="health"/> times <paramref name="factor"/>, held to what the game can take with
    /// <paramref name="bossHealth"/> on top
    /// </summary>
    public static int ScaleHealth(int health, double factor, double bossHealth = 1) =>
        (int) Math.Clamp(Math.Round(health * factor), 1, MaxModelHealth(bossHealth));
}
