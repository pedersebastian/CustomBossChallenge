using System;
using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Config;

/// <summary>One boss tier of a run: the round it arrived on, the round it was beaten on and the lives left then</summary>
public sealed record TierRun(int Tier, int Arrived, int? Beaten = null, int? Lives = null);

/// <summary>
/// How a custom boss game went (#72): when each tier arrived and was beaten, the free retries and the time played. It is
/// saved with every round, so a retry takes the tiers back to that round and a continued game goes on with them; the
/// retries and the time played are the whole run's. How long each boss was alive is not in it: the game counts that
/// itself (<see cref="RankedTime"/>).
/// </summary>
/// <param name="Tiers">The tiers that arrived, in order</param>
/// <param name="Seconds">Real time played, without pauses</param>
public sealed record RunStats(IReadOnlyList<TierRun> Tiers, int Retries = 0, double Seconds = 0)
{
    public static readonly RunStats Empty = new(Array.Empty<TierRun>());

    /// <summary>
    /// A tier arrived. One that is known already arrived before the round was saved: the game puts its boss back when it
    /// loads the round, and that is no new arrival.
    /// </summary>
    public RunStats Arrived(int tier, int round) =>
        Tiers.Any(run => run.Tier == tier) ? this : this with {Tiers = Tiers.Append(new TierRun(tier, round)).OrderBy(run => run.Tier).ToArray()};

    public RunStats Beaten(int tier, int round, int lives) =>
        this with {Tiers = Tiers.Select(run => run.Tier == tier && run.Beaten == null ? run with {Beaten = round, Lives = lives} : run).ToArray()};

    /// <summary>A free retry goes back to what was saved with a round, null when that has none</summary>
    public RunStats RetriedFrom(RunStats? saved) =>
        (saved ?? Empty) with {Retries = Retries + 1, Seconds = Seconds};

    /// <summary>
    /// A continued game goes on from the last round's, with the most retries and time any saved round has: a retry of an
    /// earlier round is noted with that one
    /// </summary>
    public static RunStats Continued(RunStats? last, IEnumerable<RunStats?> saved)
    {
        var all = saved.Append(last).OfType<RunStats>().ToArray();
        return (last ?? Empty) with
        {
            Retries = all.Select(stats => stats.Retries).DefaultIfEmpty().Max(),
            Seconds = all.Select(stats => stats.Seconds).DefaultIfEmpty().Max()
        };
    }

    /// <summary>
    /// What is known of a game saved by a version that kept no statistics: the tiers that had come by
    /// <paramref name="round"/>, each on its spawn round, and which were beaten. When a tier was beaten isn't known; it
    /// counts as beaten on the round it came, without its lives.
    /// </summary>
    /// <param name="round">The round the game was saved for: a tier that comes on it hadn't come yet</param>
    public static RunStats FromSnapshot(IReadOnlyList<int> spawnRounds, int round, int defeatedTiers) => new(
        spawnRounds.Select((spawn, index) => new TierRun(index + 1, spawn, index < defeatedTiers ? spawn : null))
            .Where(run => run.Beaten != null || run.Arrived < round).ToArray());

    /// <summary>The same, safe to show: a file can have been changed by hand</summary>
    public RunStats Sanitized() => new(
        (Tiers ?? Array.Empty<TierRun>())
        .Where(run => run is {Tier: >= TierMath.MinTiers and <= TierMath.MaxTiers, Arrived: > 0})
        .GroupBy(run => run.Tier).Select(runs => runs.First()).OrderBy(run => run.Tier).ToArray(),
        Math.Max(Retries, 0), double.IsFinite(Seconds) ? Math.Clamp(Seconds, 0, MaxSeconds) : 0);

    private const double MaxSeconds = 1000 * 3600;

    /// <summary>The rounds of a tier: "40-43", "40" when it was beaten on the round it arrived on, "40-" while it is alive</summary>
    public static string Rounds(TierRun run) =>
        run.Beaten == null ? $"{run.Arrived}-" : run.Beaten == run.Arrived ? $"{run.Arrived}" : $"{run.Arrived}-{run.Beaten}";

    /// <summary>The same once the game has ended: a tier that wasn't beaten lasted until <paramref name="ended"/></summary>
    public static string RoundsUntil(TierRun run, int ended) => Rounds(run with {Beaten = run.Beaten ?? Math.Max(ended, run.Arrived)});

    /// <summary>The time played, as "12:34" or "1:02:03"</summary>
    public static string PlayTime(double seconds)
    {
        var whole = (long) Math.Max(seconds, 0);
        return whole >= 3600 ? $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}" : $"{whole / 60}:{whole % 60:00}";
    }
}
