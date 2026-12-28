using System;
using Il2CppAssets.Scripts.Simulation;

namespace CustomBossChallenge.Api;

/// <summary>A boss that takes the player's cash, and gives it</summary>
internal static class BossCash
{
    /// <summary>The player of this game, as the game's own calls have it</summary>
    private const int ThisPlayer = -1;

    internal static double Of(Simulation? sim)
    {
        try
        {
            return sim?.GetCash(ThisPlayer) ?? 0;
        }
        catch (Exception)
        {
            // Before the match has a player, and after it
            return 0;
        }
    }

    /// <summary>Whole dollars, at most what there is</summary>
    internal static double Take(Simulation? sim, double amount)
    {
        if (sim == null || !(amount > 0)) return 0;
        var taken = Math.Floor(Math.Min(amount, Of(sim)));
        if (taken <= 0) return 0;
        sim.RemoveCash(taken, Simulation.CashType.Normal, ThisPlayer, Simulation.CashSource.Normal);
        return taken;
    }

    /// <summary>
    /// As when bloons leak: the player's shield and what else saves lives count, and the game is lost at none. Exactly as much as said,
    /// where a leak would be changed by the setup.
    /// </summary>
    internal static double TakeLives(Simulation? sim, double amount)
    {
        if (sim is not {GameOver: false} || !(amount >= 1)) return 0;
        var before = sim.Health;
        sim.TakeDamage((float) Math.Floor(Math.Min(amount, before)));
        return Math.Max(0, before - sim.Health);
    }

    internal static double Give(Simulation? sim, double amount)
    {
        if (sim == null || !(amount >= 1) || double.IsPositiveInfinity(amount)) return 0;
        var given = Math.Floor(amount);
        sim.AddCash(given, Simulation.CashType.Normal, ThisPlayer, Simulation.CashSource.Normal, null, false);
        return given;
    }
}
