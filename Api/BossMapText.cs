using System;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.GenericBehaviors;
using Il2CppAssets.Scripts.Models.Towers.Projectiles.Behaviors;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity;
using Il2CppNinjaKiwi.Common.ResourceUtils;

namespace CustomBossChallenge.Api;

/// <summary>The looks of a text on the map (<see cref="BossContext.ShowText(string, float, float, MapTextLook)"/>). Since CBC 2.19.0.</summary>
public enum MapTextLook
{
    /// <summary>Orange, as the game writes a critical hit: for what the boss does to the player</summary>
    Orange,

    /// <summary>Gold, as the game writes cash that is earned: for cash, and what is good for the player</summary>
    Gold
}

/// <summary>
/// A short text that rises from a place on the map: the game's own effect for critical hits and cash. Its prefabs are read from the
/// towers that use them, so an update of the game that moves them doesn't break it.
/// </summary>
internal static class BossMapText
{
    private static PrefabReference? orange, gold;

    /// <summary>How long the game keeps the object; the text itself has faded before that</summary>
    private const float Lifespan = 1.5f;

    internal static bool Show(Simulation? sim, string? text, float x, float y, MapTextLook look)
    {
        if (sim == null || string.IsNullOrWhiteSpace(text) || !float.IsFinite(x) || !float.IsFinite(y)) return false;
        var prefab = look == MapTextLook.Gold ? gold ??= Gold() : orange ??= Orange();
        // Not "== null": PrefabReference has an operator of its own that throws on it
        if (prefab is null) return false;
        // Over the towers and the bloons, like the game's own
        sim.CreateTextEffect(new Il2CppAssets.Scripts.Simulation.SMath.Vector3(x, y, 100), prefab, Lifespan, CbcText.Shape(text), true, DisplayCategory.Default);
        return true;
    }

    private static PrefabReference? Orange() => Tower("DartMonkey", 0, 0, 4)?.GetDescendant<ShowTextOnHitModel>()?.assetId;

    private static PrefabReference? Gold() => Tower("SniperMonkey", 0, 4, 0)?.GetDescendant<CreateTextEffectModel>()?.assetId;

    private static Model? Tower(string id, int top, int middle, int bottom)
    {
        try
        {
            return Game.instance.model.GetTower(id, top, middle, bottom);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
