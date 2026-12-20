using CustomBossChallenge.Visuals;
using UnityEngine;

namespace CustomBossChallenge.Api;

/// <summary>
/// Where a boss's own looks can go in a match, for a boss mod that draws more than the contexts of the hooks hand it
/// </summary>
public static class BossScreen
{
    /// <summary>The object the map's boss effects are under, or null outside a match</summary>
    public static Transform? MapRoot() => BossPresentation.MapRoot();

    /// <summary>The player's Ambient Map Effects setting: with it off, a boss's effects on the map are off too</summary>
    public static bool AmbientMapEffectsEnabled => BossPresentation.AmbientEffectsEnabled;

    /// <summary>
    /// The path of the game's lives and cash at the top left, e.g. to find the cash text. Custom Boss Challenge's ranked
    /// practice panel can be right under it, and the panels of several bosses aren't laid out for them: show a panel of your
    /// own only while your boss is on the map (<see cref="BossTickContext.OwnBoss"/>, <see cref="BossFrameContext.Tier"/>).
    /// </summary>
    public static string LeftHudPath => RankedHud.LeftHudPath;
}
