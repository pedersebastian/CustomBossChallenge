using System.Collections.Generic;
using System.Linq;

namespace CustomBossChallenge.Api;

/// <summary>
/// The health a boss lost in each recent frame (#442), for the questions a boss asks of its hits: how much in the last few
/// seconds, how big the biggest was. CBC feeds it from the boss's health each frame, since there is no damage hook. Kept
/// free of the game's types for the unit tests.
/// </summary>
internal sealed class HitHistory
{
    /// <summary>The longest time back it remembers, in seconds</summary>
    internal const int MaxSeconds = 60;

    private readonly Queue<(long Frame, float Damage)> hits = new();
    private long lastFrame = long.MinValue;

    /// <summary>Notes the health lost in a frame; a frame with no loss is not kept. Goes back to empty when time goes backwards (a retry).</summary>
    internal void Record(long frame, float damage)
    {
        if (frame < lastFrame) hits.Clear();
        lastFrame = frame;
        while (hits.Count > 0 && frame - hits.Peek().Frame > BossTimer.Frames(MaxSeconds)) hits.Dequeue();
        if (damage > 0) hits.Enqueue((frame, damage));
    }

    /// <summary>Forgets everything: the boss left the map</summary>
    internal void Clear()
    {
        hits.Clear();
        lastFrame = long.MinValue;
    }

    /// <summary>The health lost in the last <paramref name="seconds"/> (at most <see cref="MaxSeconds"/>) before <paramref name="frame"/></summary>
    internal float Sum(long frame, float seconds)
    {
        var from = frame - BossTimer.Frames(System.Math.Min(seconds, MaxSeconds));
        return hits.Where(hit => hit.Frame > from).Sum(hit => hit.Damage);
    }

    /// <summary>The biggest single frame's loss in the last <paramref name="seconds"/>, 0 when none</summary>
    internal float Biggest(long frame, float seconds)
    {
        var from = frame - BossTimer.Frames(System.Math.Min(seconds, MaxSeconds));
        var inside = hits.Where(hit => hit.Frame > from).Select(hit => hit.Damage).ToList();
        return inside.Count == 0 ? 0 : inside.Max();
    }
}
