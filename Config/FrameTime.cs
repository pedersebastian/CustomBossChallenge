using System;

namespace CustomBossChallenge.Config;

/// <summary>Real time that passes while the game is played, added up frame by frame</summary>
public static class FrameTime
{
    /// <summary>No frame that is played takes longer than this, in seconds</summary>
    public const float Longest = 1;

    /// <summary>
    /// What a frame of <paramref name="seconds"/> counts. One that took much longer was no play: the window was dragged, the
    /// computer slept, or something loaded.
    /// </summary>
    public static float Played(float seconds) => seconds > 0 ? Math.Min(seconds, Longest) : 0;
}
