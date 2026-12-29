using System;

namespace CustomBossChallenge;

/// <summary>
/// The parts of the mod that run inside the game's own methods, like the simulation's step or a boss's arrival. One that
/// throws is logged once and goes no further, so the parts after it run and the match goes on: an exception would
/// otherwise skip the rest of the patch, in every step from then on. What is done every step gets what it needs as an
/// argument, so nothing is allocated for it.
/// </summary>
internal static class Contained
{
    /// <summary>Tests only: the part that throws instead of running</summary>
    internal static string? FailPart { get; set; }

    internal static void Run(string part, Action action) => Run(part, action, static run => run());

    internal static void Run<T>(string part, T with, Action<T> action)
    {
        try
        {
            if (FailPart == part) throw new InvalidOperationException("test");
            action(with);
        }
        catch (Exception e)
        {
            CustomBossChallenge.TellFailed(part, e);
        }
    }
}
