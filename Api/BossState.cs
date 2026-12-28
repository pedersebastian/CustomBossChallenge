using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CustomBossChallenge.Api;

/// <summary>
/// Names and values as the text a boss saves with each round: made in <see cref="ModCustomBoss.SaveState"/> and read back
/// from <see cref="BossMatchContext.ResumedState"/>. The same in every language of the computer, and reading never fails:
/// a value that isn't there or can't be read, such as one from another version of the mod, is the default you ask with.
/// Since CBC 2.19.0. Kept free of the game's types for the unit tests.
/// <code>
/// public override string? SaveState(BossMatchContext context) => new BossState().Set("stolen", stolen).Set("tier", tier).ToString();
/// public override void OnMatchStart(BossMatchContext context)
/// {
///     var saved = BossState.Read(context.ResumedState);
///     stolen = saved.Get("stolen", 0.0);
///     tier = saved.Get("tier", 0);
/// }
/// </code>
/// </summary>
public sealed class BossState
{
    private readonly Dictionary<string, string> values = new(StringComparer.Ordinal);

    /// <summary>Reads what <see cref="ToString"/> made. Null and text that is something else give an empty state.</summary>
    public static BossState Read(string? text)
    {
        var state = new BossState();
        foreach (var part in (text ?? "").Split(';'))
        {
            var equals = part.IndexOf('=');
            if (equals > 0) state.values[Plain(part[..equals])] = Plain(part[(equals + 1)..]);
        }

        return state;
    }

    /// <summary>Whether there is nothing in it, as after a new match's <see cref="Read"/></summary>
    public bool IsEmpty => values.Count == 0;

    /// <summary>Whether there is a value of this name</summary>
    public bool Has(string name) => values.ContainsKey(name);

    /// <summary>Sets a whole number</summary>
    public BossState Set(string name, long value) => Put(name, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Sets a number</summary>
    public BossState Set(string name, double value) => Put(name, value.ToString("R", CultureInfo.InvariantCulture));

    /// <summary>Sets yes or no</summary>
    public BossState Set(string name, bool value) => Put(name, value ? "1" : "0");

    /// <summary>Sets a text; null takes the name out</summary>
    public BossState Set(string name, string? value) => Put(name, value);

    /// <summary>Saves how long a timer has left, or that it isn't running, for <see cref="Restart"/></summary>
    public BossState Set(string name, BossTimer timer, long frame) => Set(name, timer.IsRunning ? timer.SecondsLeft(frame) : -1.0);

    /// <summary>The whole number of this name, or <paramref name="otherwise"/></summary>
    public int Get(string name, int otherwise) =>
        values.TryGetValue(name, out var text) && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : otherwise;

    /// <summary>The number of this name, or <paramref name="otherwise"/>, also when it isn't a real number</summary>
    public double Get(string name, double otherwise) =>
        values.TryGetValue(name, out var text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : otherwise;

    /// <summary>The number of this name, or <paramref name="otherwise"/></summary>
    public float Get(string name, float otherwise) => Get(name, (double) otherwise) is var value && float.IsFinite((float) value) ? (float) value : otherwise;

    /// <summary>The yes or no of this name, or <paramref name="otherwise"/></summary>
    public bool Get(string name, bool otherwise) => values.TryGetValue(name, out var text) ? text switch {"1" => true, "0" => false, _ => otherwise} : otherwise;

    /// <summary>The text of this name, or null</summary>
    public string? Get(string name) => values.TryGetValue(name, out var text) ? text : null;

    /// <summary>
    /// Starts the timer with the time it had left when it was saved, or stops it if it wasn't running then. A state without the
    /// timer leaves it as it is.
    /// </summary>
    public void Restart(string name, BossTimer timer, long frame)
    {
        if (!Has(name)) return;
        var left = Get(name, -1.0);
        if (left < 0) timer.Stop();
        else timer.Start(frame, (float) left);
    }

    /// <summary>
    /// The text to give <see cref="ModCustomBoss.SaveState"/>; it is empty when nothing is set. At most
    /// <see cref="CbcApi.MaxBossStateLength"/> characters are saved, so not a line for every tower.
    /// </summary>
    public override string ToString() => string.Join(";", values.Select(value => $"{Escaped(value.Key)}={Escaped(value.Value)}"));

    private BossState Put(string name, string? value)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("A value needs a name", nameof(name));
        if (value == null) values.Remove(name);
        else values[name] = value;
        return this;
    }

    private static string Escaped(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (var letter in text)
        {
            if (letter is '%' or ';' or '=') escaped.Append('%').Append(((int) letter).ToString("X2", CultureInfo.InvariantCulture));
            else escaped.Append(letter);
        }

        return escaped.ToString();
    }

    private static string Plain(string text) => text.Replace("%3B", ";").Replace("%3D", "=").Replace("%25", "%");
}
