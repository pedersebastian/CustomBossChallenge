using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;

namespace CustomBossChallenge.Api;

/// <summary>
/// Puts the bosses other mods add (<see cref="ModCustomBoss"/>) on CBC's list (<see cref="BossRegistry"/>) and finds them
/// again. Nothing here throws at a boss mod's expense: a boss that can't be added is logged with its mod's name and left
/// out, and the rest load as before (#363). <see cref="Default"/> is the one the mod uses; the tests make their own with a
/// registry of their own.
/// </summary>
internal sealed class BossApi
{
    public static BossApi Default { get; } = new(BossRegistry.Default);

    private readonly BossRegistry registry;
    private readonly Dictionary<BossType, IBossDefinition> definitions = new();
    private readonly HashSet<IBossDefinition> seen = new(ReferenceEqualityComparer.Instance);

    public BossApi(BossRegistry registry) => this.registry = registry;

    /// <summary>
    /// Adds every boss Mod Helper has found. Mod Helper calls <c>Register()</c> of each when it registers its content,
    /// which is what normally does it; this is for a boss that was missed, and is safe to call again.
    /// </summary>
    internal static void Discover()
    {
        try
        {
            foreach (var boss in ModContent.GetContent<ModCustomBoss>().ToList()) Add(boss);
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"Couldn't look for bosses from other mods: {e}");
        }
    }

    internal static void Add(ModCustomBoss boss) => Default.Register(boss, ModHelperData.Version);

    internal static int AddModels(GameModel gameModel) => Default.AddModelsTo(gameModel);

    /// <summary>The definition of a mod boss, or null for the game's bosses</summary>
    internal static ModCustomBoss? DefinitionOf(BossType boss) => Default.Find(boss) as ModCustomBoss;

    /// <summary>
    /// Adds a boss. The same boss again does nothing, and so doesn't log twice. Never throws.
    /// </summary>
    /// <param name="cbcVersion">The version of this Custom Boss Challenge, what <c>MinCbcVersion</c> is compared with</param>
    /// <returns>Whether the boss was added</returns>
    internal bool Register(IBossDefinition boss, string cbcVersion)
    {
        if (!seen.Add(boss)) return definitions.ContainsValue(boss);

        var name = boss.GetType().Name;
        var source = "another mod";
        try
        {
            source = boss.SourceName;
            name = boss.BossName;
            var problem = CbcApi.Problem(boss.ApiVersion, boss.MinCbcVersion, cbcVersion)
                          ?? CbcApi.TablesProblem(boss.TierHealth, boss.EliteTierHealth, boss.TierSpeed, boss.EliteTierSpeed);
            BossInfo? info = null;
            if (problem == null)
            {
                var rating = new BossRating(boss.DifficultyWeight, boss.SkullWeight, boss.OwnSkulls, boss.EliteOwnSkulls);
                (info, problem) = registry.Register(name, boss.Host, () => boss.IsAvailable, source, rating, boss);
            }

            if (info == null)
            {
                ModHelper.Warning<CustomBossChallenge>($"The boss {name} of {source} is not added: {problem}");
                return false;
            }

            boss.SetRegistered(info.Id);
            definitions[info.Id] = boss;
            ModHelper.Msg<CustomBossChallenge>($"Added the boss {info.Name} of {source}, made from {info.Host}");
            return true;
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"The boss {name} of {source} is not added: {e}");
            return false;
        }
    }

    internal IBossDefinition? Find(BossType boss) => definitions.GetValueOrDefault(boss);

    /// <summary>
    /// Adds the models of every boss to a game model, whether or not it can be picked now: the Boss Creator reads the
    /// models, and a boss switched on at the main menu has to have them. One that throws is logged and skipped.
    /// </summary>
    /// <returns>How many models were added</returns>
    internal int AddModelsTo(GameModel gameModel)
    {
        var added = 0;
        foreach (var (id, boss) in definitions.OrderBy(pair => registry.Name(pair.Key), StringComparer.OrdinalIgnoreCase).ToList())
        {
            try
            {
                added += boss.AddToGameModel(gameModel);
            }
            catch (Exception e)
            {
                ModHelper.Warning<CustomBossChallenge>($"Couldn't add the models of the boss {registry.Name(id)}: {e}");
            }
        }

        return added;
    }
}
