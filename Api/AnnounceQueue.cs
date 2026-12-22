using System;
using System.Collections.Generic;

namespace CustomBossChallenge.Api;

/// <summary>
/// The short messages a boss puts on the screen with <c>Announce</c> (#446): one at a time, each for its time, the next
/// after it. Kept free of the game's types for the unit tests; <see cref="Visuals.Announcer"/> draws what it says.
/// </summary>
internal sealed class AnnounceQueue
{
    /// <summary>The most messages waiting; a boss that announces every frame can't grow it, the oldest waiting one goes</summary>
    internal const int MaxWaiting = 5;

    /// <summary>The longest text kept, in characters: this is for a line, not a paragraph</summary>
    internal const int MaxLength = 120;

    internal const float MinSeconds = 1f;
    internal const float MaxSeconds = 10f;

    /// <summary>How long a message takes to fade in and out, in seconds</summary>
    internal const float FadeSeconds = 0.4f;

    private readonly Queue<(string Text, float Seconds)> waiting = new();
    private string? current;
    private float start;
    private float end;

    /// <summary>Whether there is nothing shown or waiting</summary>
    internal bool IsEmpty => current == null && waiting.Count == 0;

    /// <summary>
    /// Adds a message. An empty one is ignored, and so is one the same as the message shown now or the last waiting: a
    /// boss that announces the same thing every frame shows it once.
    /// </summary>
    internal void Add(string? text, float seconds)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();
        if (text.Length > MaxLength) text = Cut(text);
        var last = waiting.Count > 0 ? waiting.ToArray()[^1].Text : current;
        if (text == last) return;

        if (waiting.Count >= MaxWaiting) waiting.Dequeue();
        waiting.Enqueue((text, float.IsNaN(seconds) ? 3f : Math.Clamp(seconds, MinSeconds, MaxSeconds)));
    }

    /// <summary>
    /// <paramref name="text"/> cut to <see cref="MaxLength"/>, not in the middle of a surrogate pair (half an emoji shows as
    /// a box) or of a rich text tag (#478). A text that starts with a &lt; that never ends, like "&lt;3 ...", keeps it: cut there,
    /// nothing would be left, and the message would show as an empty one (#504)
    /// </summary>
    private static string Cut(string text)
    {
        var length = MaxLength;
        if (char.IsHighSurrogate(text[length - 1])) length--;
        var open = text.LastIndexOf('<', length - 1);
        if (open > 0 && text.IndexOf('>', open, length - open) < 0) length = open;
        return text[..length].TrimEnd();
    }

    /// <summary>
    /// The message to show at <paramref name="now"/> (seconds, from any clock that only goes forward) and how visible it is,
    /// from 0 to 1; null when there is none. Starts the next message when the one before is over.
    /// </summary>
    internal (string Text, float Alpha)? Current(float now)
    {
        if (current != null && now >= end) current = null;
        if (current == null && waiting.Count > 0)
        {
            var (text, seconds) = waiting.Dequeue();
            current = text;
            start = now;
            end = now + seconds;
        }
        if (current == null) return null;

        var fade = Math.Min(FadeSeconds, (end - start) / 2);
        var alpha = fade <= 0 ? 1 : Math.Min((now - start) / fade, (end - now) / fade);
        return (current, Math.Clamp(alpha, 0f, 1f));
    }

    /// <summary>Forgets everything: the match is over</summary>
    internal void Clear()
    {
        waiting.Clear();
        current = null;
    }
}
