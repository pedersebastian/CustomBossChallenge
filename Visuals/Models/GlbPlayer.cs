using System.Collections.Generic;

namespace CustomBossChallenge.Visuals.Models;

/// <summary>
/// Plays a model's animations: one that goes round and round, and one at a time over it. It goes softly from one to the next. Kept free
/// of the game's types for the unit tests.
/// </summary>
internal sealed class GlbPlayer
{
    /// <summary>How long it takes to go over from one animation to the next, in seconds</summary>
    internal const float BlendSeconds = 0.15f;

    private readonly GlbModel model;
    private readonly GlbModel.Pose[] before;
    private GlbModel.Clip? loop, over;
    private float loopTime, overTime, blend = BlendSeconds;
    private bool holds;

    internal GlbPlayer(GlbModel model, string? loop = null)
    {
        this.model = model;
        Poses = new GlbModel.Pose[model.Parts.Count];
        before = new GlbModel.Pose[model.Parts.Count];
        if (loop != null) model.Clips.TryGetValue(loop, out this.loop);
        Pose();
    }

    /// <summary>Where each part is now, in the one it hangs on</summary>
    internal GlbModel.Pose[] Poses { get; }

    /// <summary>What goes round, or null when it stands still</summary>
    internal string? Looping => loop?.Name;

    /// <summary>What plays over it, or null</summary>
    internal string? Playing => over?.Name;

    /// <summary>Whether the last animation has come to its end, where it stays</summary>
    internal bool Ended => holds && over != null && overTime >= over.Seconds;

    /// <summary>Changes what goes round; null for standing still</summary>
    /// <returns>Whether the model has it</returns>
    internal bool Loop(string? name)
    {
        GlbModel.Clip? next = null;
        if (name != null && !model.Clips.TryGetValue(name, out next)) return false;
        if (next == loop) return true;
        if (over == null) Leave();
        (loop, loopTime) = (next, 0);
        return true;
    }

    /// <summary>Plays an animation once, from its start, in place of one that plays. After one that holds, nothing more comes.</summary>
    /// <param name="hold">It is the last: it stays as it ends</param>
    /// <returns>Whether it plays</returns>
    internal bool Play(string name, bool hold = false)
    {
        if (holds || !model.Clips.TryGetValue(name, out var next)) return false;
        Leave();
        (over, overTime, holds) = (next, 0, hold);
        return true;
    }

    private void Leave()
    {
        Poses.CopyTo(before, 0);
        blend = 0;
    }

    internal void Advance(float seconds)
    {
        if (seconds <= 0) return;
        loopTime += seconds;
        if (loop is {Seconds: > 0}) loopTime %= loop.Seconds;
        blend += seconds;
        if (over != null)
        {
            overTime += seconds;
            if (overTime >= over.Seconds && !holds)
            {
                Leave();
                over = null;
            }
        }

        Pose();
    }

    private void Pose()
    {
        for (var i = 0; i < Poses.Length; i++)
        {
            var rest = model.Parts[i].Rest;
            // A part an animation says nothing about goes on as in the one under it
            var pose = Track(over, i)?.At(overTime, rest) ?? Track(loop, i)?.At(loopTime, rest) ?? rest;
            Poses[i] = blend < BlendSeconds ? GlbModel.Pose.Lerp(before[i], pose, blend / BlendSeconds) : pose;
        }
    }

    private static GlbModel.Track? Track(GlbModel.Clip? clip, int part) => clip?.Tracks.GetValueOrDefault(part);
}
