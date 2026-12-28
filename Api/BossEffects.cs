using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Effects;
using Il2CppAssets.Scripts.Models.GenericBehaviors;
using Il2CppAssets.Scripts.Simulation;
using Il2CppAssets.Scripts.Unity;
using Il2CppNinjaKiwi.Common.ResourceUtils;

namespace CustomBossChallenge.Api;

/// <summary>
/// The game's own explosions, flashes and puffs, for a boss to use (<see cref="BossContext.ShowEffect(string, string, float, float, float)"/>).
/// Found by the names they have on the towers and bloons that make them, so a mod needs no Unity project of its own to show
/// something; one that a game update takes away is only not seen, and said once in the log.
/// </summary>
internal static class BossEffects
{
    private const string Prefix = "EffectModel_";

    private readonly record struct Effect(string Name, PrefabReference Prefab, float Scale, float Seconds);

    private static readonly Dictionary<string, Effect[]> Known = [];
    private static readonly HashSet<string> Missing = [];
    private static readonly Random Pick = new();

    /// <summary>How many were shown, for tests</summary>
    internal static int Shown { get; private set; }

    /// <summary>The names of the effects a tower or bloon has, or null when there is no such tower or bloon</summary>
    internal static IReadOnlyList<string>? Names(string from) =>
        Of(from)?.Select(effect => effect.Name).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();

    internal static bool Show(Simulation? sim, string from, string name, float x, float y, float scale)
    {
        if (sim == null || !float.IsFinite(x) || !float.IsFinite(y) || !(scale > 0) || !float.IsFinite(scale)) return false;
        var fitting = string.IsNullOrEmpty(from)
            ? []
            : Of(from)?.Where(effect => effect.Name.StartsWith(name ?? "", StringComparison.OrdinalIgnoreCase)).ToArray() ?? [];
        if (fitting.Length == 0)
        {
            if (Missing.Add($"{from}/{name}"))
                ModHelper.Warning<CustomBossChallenge>($"A boss asked for the effect {name} of {from}, which the game hasn't got. \"boss effects {from}\" in the console lists them.");
            return false;
        }

        var shown = fitting[Pick.Next(fitting.Length)];
        // Over the towers and the bloons, and gone by itself
        // The rest as the game has it: a limit of 0 is none at all
        sim.SpawnEffect(shown.Prefab, new Il2CppAssets.Scripts.Simulation.SMath.Vector3(x, y, 50), 0, shown.Scale * scale, shown.Seconds,
            displayCategory: DisplayCategory.Effect);
        Shown++;
        return true;
    }

    private static Effect[]? Of(string from)
    {
        if (Known.TryGetValue(from, out var known)) return known;
        var game = Game.instance?.model;
        if (game == null) return null;
        if (game.towers.FirstOrDefault(tower => tower.name == from) is { } owner)
            return Known[from] = Usable(EffectsIn(owner));
        if (!game.DoesBloonExist(from)) return null;
        var bloon = game.GetBloon(from);
        return Known[from] = Usable(bloon.GetBehaviors<PopEffectModel>().Select(pop => new Effect("Pop", pop.displayAssetId, 1, 1))
            .Concat(EffectsIn(bloon)));
    }

    /// <summary>
    /// Most have no name of their own in the game, the explosions least of all. Those get the name of what shows them, a
    /// CreateEffectOnContactModel's being "Contact".
    /// </summary>
    private static IEnumerable<Effect> EffectsIn(Model owner)
    {
        foreach (var model in owner.GetDescendants<Model>().ToList().Prepend(owner))
        {
            if (model.childDependants == null) continue;
            foreach (var child in model.childDependants)
            {
                if (child?.TryCast<EffectModel>() is not { } effect) continue;
                var name = effect.name.StartsWith(Prefix) ? effect.name[Prefix.Length..] : effect.name;
                if (string.IsNullOrWhiteSpace(name)) name = AfterWhat(model.GetIl2CppType().Name);
                yield return new Effect(name, effect.assetId, effect.scale, effect.lifespan);
            }
        }
    }

    private static string AfterWhat(string type)
    {
        if (type.EndsWith("Model")) type = type[..^"Model".Length];
        return type.StartsWith("CreateEffectOn") ? type["CreateEffectOn".Length..] : type;
    }

    /// <summary>
    /// One without a picture shows nothing, and one that lasts for ever would never go. Different ones of the same name get a number, in
    /// the order they are in the tower: "Contact1" and "Contact2", or either for "Contact".
    /// </summary>
    private static Effect[] Usable(IEnumerable<Effect> effects) => effects
        .Where(effect => effect.Prefab is not null && !string.IsNullOrEmpty(effect.Prefab.AssetGUID))
        .Select(effect => effect with {Scale = effect.Scale > 0 ? effect.Scale : 1, Seconds = effect.Seconds is > 0 and < 10 ? effect.Seconds : 2})
        .DistinctBy(effect => (effect.Name, effect.Prefab.AssetGUID, effect.Scale))
        .GroupBy(effect => effect.Name)
        .SelectMany(same => same.Count() == 1 ? same : same.Select((effect, i) => effect with {Name = $"{effect.Name}{i + 1}"}))
        .ToArray();
}
