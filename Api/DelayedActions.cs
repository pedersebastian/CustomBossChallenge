using System;
using System.Collections.Generic;

namespace CustomBossChallenge.Api;

/// <summary>
/// What a boss does after some seconds (<see cref="BossContext.After"/>), in the order it is due. What was asked for while a boss was
/// on the map is that boss's, and dropped when it is gone. Kept free of the game's types for the unit tests.
/// </summary>
internal sealed class DelayedActions<TContext>
{
    private readonly List<(long Due, IntPtr Body, Action<TContext> Action)> waiting = [];

    public int Count => waiting.Count;

    public void Add(long frame, float seconds, IntPtr body, Action<TContext> action) =>
        waiting.Add((frame + Math.Max(1, BossTimer.Frames(seconds)), body, action));

    public void Clear() => waiting.Clear();

    /// <summary>
    /// Does what is due at <paramref name="frame"/> with <paramref name="body"/> on the map, or zero without a living boss. One that
    /// throws is given to <paramref name="failed"/>, and the others are done.
    /// </summary>
    public void Run(long frame, IntPtr body, TContext context, Action<Exception> failed)
    {
        if (waiting.Count == 0) return;
        waiting.RemoveAll(entry => entry.Body != IntPtr.Zero && entry.Body != body);
        // Taken out before any is done: one may add another, which is due in a later frame
        var due = waiting.FindAll(entry => entry.Due <= frame);
        if (due.Count == 0) return;
        waiting.RemoveAll(entry => entry.Due <= frame);
        due.Sort((a, b) => a.Due.CompareTo(b.Due));
        foreach (var entry in due)
        {
            try
            {
                entry.Action(context);
            }
            catch (Exception e)
            {
                failed(e);
            }
        }
    }
}
