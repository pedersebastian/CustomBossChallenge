using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CustomBossChallenge.Api;

/// <summary>
/// The boss's own rounds, for <see cref="ModCustomBoss.RoundSetJson"/>, written in code instead of in the game's JSON. A round that isn't
/// mentioned stays the game's.
/// <code>
/// private static readonly string Rounds = new BossRoundSet()
///     .Round(39).Bloons("White", 40, lasts: 12).Bloons("ZebraCamo", 20, start: 6, lasts: 8)
///     .AddTo(45).Bloons("Purple", 15)
///     .ToJson();
///
/// public override string? RoundSetJson => Rounds;
/// </code>
/// A wrong number throws where it is written. Whether the game has the bloons is for a test to say: <c>BossContractTest</c> checks it.
/// Since CBC 2.19.0.
/// </summary>
public sealed class BossRoundSet
{
    private sealed record Group(string Bloon, int Count, double Start, double Lasts);

    private readonly SortedDictionary<int, (bool Adds, List<Group> Groups)> rounds = new();
    private List<Group>? current;

    /// <summary>The rounds it has something for, in order</summary>
    public IReadOnlyList<int> Rounds => rounds.Keys.ToArray();

    /// <summary>The next <see cref="Bloons"/> are all that comes in this round, in place of what the game has there</summary>
    /// <param name="number">The round as the game shows it, 1 for the first</param>
    public BossRoundSet Round(int number) => Begin(number, false);

    /// <summary>The next <see cref="Bloons"/> come in this round together with what the game has there</summary>
    /// <param name="number">The round as the game shows it, 1 for the first</param>
    public BossRoundSet AddTo(int number) => Begin(number, true);

    private BossRoundSet Begin(int number, bool adds)
    {
        if (number < 1) throw new ArgumentOutOfRangeException(nameof(number), number, "The first round is 1");
        if (rounds.ContainsKey(number)) throw new ArgumentException($"Round {number} is there already", nameof(number));
        rounds[number] = (adds, current = []);
        return this;
    }

    /// <summary>A group of bloons in the round begun last</summary>
    /// <param name="bloon">The game's id with what the bloon has in its name: <c>"LeadRegrowFortifiedCamo"</c>; or one of your own</param>
    /// <param name="count">How many</param>
    /// <param name="start">When the first of them comes, in seconds from the start of the round</param>
    /// <param name="lasts">The seconds from the first of them to the last; 0 for all at once</param>
    public BossRoundSet Bloons(string bloon, int count = 1, double start = 0, double lasts = 0)
    {
        if (current == null) throw new InvalidOperationException("Begin a round first, with Round or AddTo");
        if (string.IsNullOrWhiteSpace(bloon)) throw new ArgumentException("A group needs a bloon", nameof(bloon));
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "A group has at least one bloon");
        if (!(start >= 0) || double.IsInfinity(start)) throw new ArgumentOutOfRangeException(nameof(start), start, "The start is 0 or more seconds");
        if (!(lasts >= 0) || double.IsInfinity(lasts)) throw new ArgumentOutOfRangeException(nameof(lasts), lasts, "It lasts 0 or more seconds");
        current.Add(new Group(bloon, count, start, lasts));
        return this;
    }

    /// <summary>
    /// The set in the game's JSON. Keep it in a field, as in the example: <see cref="ModCustomBoss.RoundSetJson"/> is asked for often.
    /// </summary>
    public string ToJson()
    {
        if (rounds.FirstOrDefault(round => round.Value.Groups.Count == 0) is {Key: > 0} empty)
            throw new InvalidOperationException($"Round {empty.Key} has no bloons");

        var json = new StringBuilder("{\"scale\":1,\"rounds\":[");
        foreach (var (number, (adds, groups)) in rounds)
        {
            if (json[^1] != '[') json.Append(',');
            json.Append($"{{\"roundNumber\":{number},\"addToRound\":{(adds ? "true" : "false")},\"bloonGroups\":[");
            json.Append(string.Join(",", groups.Select(group => $"{{\"bloon\":{Newtonsoft.Json.JsonConvert.ToString(group.Bloon)},\"count\":{group.Count}," +
                                                                $"\"start\":{Seconds(group.Start)},\"duration\":{Seconds(group.Lasts)}}}")));
            json.Append("]}");
        }

        return json.Append("]}").ToString();
    }

    private static string Seconds(double seconds) => seconds.ToString("0.0##", CultureInfo.InvariantCulture);
}
