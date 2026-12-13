namespace CustomBossChallenge.Api;

/// <summary>
/// A timer counted in simulation frames, for a boss that does something after some seconds or every few (#438). The game
/// runs 60 simulation frames to a second, also in fast forward, so what a boss times with this plays out the same at any
/// speed. Give it <see cref="BossTickContext.Frame"/>. Since CBC 2.17.0.
/// <para>
/// A timer is the boss's own field and is not saved: after a retry or in a continued game it is as new. To keep one,
/// return <see cref="SecondsLeft"/> from <see cref="ModCustomBoss.SaveState"/> and <see cref="Start"/> the timer again
/// with it in <see cref="ModCustomBoss.OnMatchStart"/>. Kept free of the game's types for the unit tests.
/// </para>
/// </summary>
public sealed class BossTimer
{
    /// <summary>How many simulation frames are a second</summary>
    public const int FramesPerSecond = 60;

    /// <summary>
    /// The most frames a timer counts: hundreds of millions of years, so endless seconds make a timer that never goes off while
    /// a frame added to it can't wrap around (#478)
    /// </summary>
    public const long MaxFrames = 1L << 60;

    /// <summary>The frames in <paramref name="seconds"/>, rounded, not below zero and not above <see cref="MaxFrames"/></summary>
    public static long Frames(float seconds)
    {
        if (seconds <= 0 || float.IsNaN(seconds)) return 0;
        var frames = System.Math.Round((double) seconds * FramesPerSecond);
        return frames >= MaxFrames ? MaxFrames : (long) frames;
    }

    /// <summary>Whether the timer is counting</summary>
    public bool IsRunning { get; private set; }

    /// <summary>The frame it goes off at; meaningless while it isn't <see cref="IsRunning"/></summary>
    public long DueFrame { get; private set; }

    /// <summary>Starts the timer, or starts it over: it goes off <paramref name="seconds"/> after <paramref name="frame"/></summary>
    public void Start(long frame, float seconds)
    {
        IsRunning = true;
        DueFrame = frame + Frames(seconds);
    }

    /// <summary>Stops the timer without it going off</summary>
    public void Stop() => IsRunning = false;

    /// <summary>Whether the time is up: stays true until the timer is started again or stopped</summary>
    public bool IsDue(long frame) => IsRunning && frame >= DueFrame;

    /// <summary>One-shot: true once when the time is up, and the timer stops</summary>
    public bool Fire(long frame)
    {
        if (!IsDue(frame)) return false;
        IsRunning = false;
        return true;
    }

    /// <summary>
    /// A timer that goes off again and again: true once each <paramref name="seconds"/>. The first call starts it and is
    /// false. A pause longer than the interval (the boss wasn't asked) gives one true, not a burst.
    /// </summary>
    public bool Every(long frame, float seconds)
    {
        if (!IsRunning)
        {
            Start(frame, seconds);
            return false;
        }
        if (frame < DueFrame) return false;
        DueFrame = frame + System.Math.Max(1, Frames(seconds));
        return true;
    }

    /// <summary>How many seconds are left, 0 when the time is up or the timer isn't running</summary>
    public float SecondsLeft(long frame) => IsRunning ? System.Math.Max(0, DueFrame - frame) / (float) FramesPerSecond : 0;
}
