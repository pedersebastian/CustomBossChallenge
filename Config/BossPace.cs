using System;
using System.Collections.Generic;

namespace CustomBossChallenge.Config;

/// <summary>
/// How fast a boss is losing health (#86): the damage per second over the last <see cref="WindowSeconds"/>, and how long
/// the rest takes at that pace. It is measured from the boss's health, so it works the same for every boss, and in the
/// game's own frames, so fast forward and pauses change nothing. Pure, so it can be unit tested.
/// </summary>
public sealed class BossPace
{
    /// <summary>
    /// Long enough to even out a boss that heals now and then (Lych, every 9 seconds) or can't be hit for a moment at a
    /// skull, short enough to show what a new tower does
    /// </summary>
    public const int WindowSeconds = 10;

    /// <summary>The shortest time the first hits are averaged over, so the first one doesn't show as a huge pace</summary>
    private const double MinSeconds = 1;

    private const long Window = (long) (WindowSeconds * RankedTime.FramesPerSecond);

    private readonly Queue<(long Frame, double Lost, double Gained)> changes = new();
    private int tier;
    private double maxHealth;
    private double health = -1;
    private long lastFrame;

    /// <summary>
    /// The frame of the first hit: a boss can't be hit in its first seconds, which are no part of the pace. Nor is a time
    /// of <see cref="WindowSeconds"/> or more without a hit, as when it is out of every tower's range: the next hit counts
    /// as the first again
    /// </summary>
    private long? firstHit;

    /// <summary>
    /// Notes the boss's health in a frame. Another tier, another most health and a time that goes backwards (a retry)
    /// start over.
    /// </summary>
    public void Record(long frame, int bossTier, double bossHealth, double bossMaxHealth)
    {
        if (health < 0 || bossTier != tier || Math.Abs(bossMaxHealth - maxHealth) > 0.5 || frame < lastFrame)
        {
            Clear();
            (tier, maxHealth, health, lastFrame) = (bossTier, bossMaxHealth, bossHealth, frame);
            return;
        }

        var change = health - bossHealth;
        if (change != 0)
        {
            // Healing before the first hit says nothing of the pace
            if (change > 0 && (firstHit == null || changes.Count == 0)) firstHit = lastFrame;
            if (firstHit != null) changes.Enqueue((frame, Math.Max(change, 0), Math.Max(-change, 0)));
        }
        health = bossHealth;
        lastFrame = frame;
        while (changes.Count > 0 && frame - changes.Peek().Frame >= Window) changes.Dequeue();
    }

    /// <summary>Forgets the boss: it left the map</summary>
    public void Clear()
    {
        changes.Clear();
        health = -1;
        firstHit = null;
    }

    /// <summary>The health it lost per second of the game, what it healed not taken off; null until it is hit</summary>
    public double? DamagePerSecond => Sum() is var (lost, _, seconds) ? lost / seconds : null;

    /// <summary>
    /// How long the health it has left lasts at this pace, with what it heals taken off; null when it isn't losing any
    /// </summary>
    public TimeSpan? TimeLeft
    {
        get
        {
            if (Sum() is not var (lost, gained, seconds) || lost <= gained) return null;
            var left = health / ((lost - gained) / seconds);
            return left <= MaxSeconds ? TimeSpan.FromSeconds(Math.Max(left, 0)) : null;
        }
    }

    /// <summary>A pace that needs longer than this doesn't beat the boss: no time is shown</summary>
    private const double MaxSeconds = 100 * 60 - 1;

    private (double Lost, double Gained, double Seconds)? Sum()
    {
        if (firstHit is not { } first) return null;
        double lost = 0, gained = 0;
        foreach (var change in changes)
        {
            lost += change.Lost;
            gained += change.Gained;
        }
        var seconds = Math.Min(lastFrame - first, Window) / RankedTime.FramesPerSecond;
        return (lost, gained, Math.Max(seconds, MinSeconds));
    }
}
