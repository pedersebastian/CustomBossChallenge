using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Menus;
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

    /// <summary>The bosses whose models couldn't be added the last time: not available until they can (#390)</summary>
    private readonly HashSet<BossType> withoutModels = [];

    public BossApi(BossRegistry registry) => this.registry = registry;

    /// <summary>
    /// Tests only: a definition to ask in place of the one a boss was added with, so a stub can give a real boss's game its
    /// own rounds, problems and weight without a boss of its own on the list. Put back to null afterwards.
    /// </summary>
    internal Func<BossType, IBossDefinition?>? DefinitionOverride { get; set; }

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

    internal static void Add(ModCustomBoss boss) => Default.Register(boss, CbcApi.CbcVersion);

    internal static int AddModels(GameModel gameModel) => Default.AddModelsTo(gameModel);

    /// <summary>
    /// Makes a boss's models and those of its own bloons again in the game's own model, which every match copies: for a number that
    /// "boss set" changed. The old ones come back if the boss fails to.
    /// </summary>
    /// <returns>What it failed with, or null</returns>
    internal static string? RemakeModels(ModCustomBoss boss)
    {
        if (!boss.IsRegistered || Il2CppAssets.Scripts.Unity.Game.instance?.model is not { } gameModel) return null;
        string? problem = null;
        List<Il2CppAssets.Scripts.Models.Bloons.BloonModel> old = new();
        try
        {
            var ids = new[] {false, true}.SelectMany(elite => Enumerable.Range(1, CbcApi.Tiers).Select(tier => BossOptions.BossIdOf(boss.Boss, elite, tier)))
                .Concat(boss.OwnedBloonIds).ToHashSet();
            old = gameModel.bloons.Where(model => ids.Contains(model.id)).ToList();
            gameModel.bloons = gameModel.bloons.Where(model => !ids.Contains(model.id)).ToArray();
            foreach (var model in old) gameModel.bloonsByName.Remove(model.id);
            boss.AddToGameModel(gameModel);
        }
        catch (Exception e)
        {
            problem = e.Message;
        }

        // What it had and didn't make again too
        var missing = old.Sum(model => ModCustomBoss.AddModel(gameModel, model));
        return problem ?? (missing > 0 ? $"{missing} of its models were not made again" : null);
    }

    /// <summary>The definition of a mod boss, or null for the game's bosses</summary>
    internal static ModCustomBoss? DefinitionOf(BossType boss) => Default.Find(boss) as ModCustomBoss;

    /// <summary>The definition of the boss with the name, or null</summary>
    internal IBossDefinition? FindByName(string name) =>
        registry.TryParse(name, out var boss) ? Find(boss) : null;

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
                          ?? CbcApi.TablesProblem(boss.TierHealth, boss.EliteTierHealth, boss.TierSpeed, boss.EliteTierSpeed)
                          ?? CbcApi.ExtraTablesProblem(boss.ExtraTierHealth, boss.EliteExtraTierHealth, boss.ExtraTierSpeed, boss.EliteExtraTierSpeed)
                          ?? CbcApi.ExtraColoursProblem(boss.ExtraTierColours)
                          ?? CbcApi.BodyColoursProblem(boss.BodyColours) ?? CbcApi.BodyColoursProblem(boss.EliteBodyColours)
                          ?? CbcApi.RatingProblem(boss.DifficultyWeight, boss.SkullWeight, boss.OwnSkulls, boss.EliteOwnSkulls)
                          // The registry would trim it, but the models are named with BossName as it is (#420)
                          ?? (name != name?.Trim() ? $"the name \"{name}\" has spaces around it" : null);
            BossInfo? info = null;
            if (problem == null)
            {
                var rating = new BossRating(boss.DifficultyWeight, boss.SkullWeight, boss.OwnSkulls, boss.EliteOwnSkulls);
                // A round set that can't be read refuses the boss: it would fail in a match, which is worse
                if (boss.RoundSetJson is { } rounds) problem = RoundsProblem(rounds);
                if (problem == null)
                {
                    var id = default(BossType);
                    (info, problem) = registry.Register(name, boss.Host, () => !withoutModels.Contains(id) && Ask(id, boss).IsAvailable, source, rating, boss,
                        () => Ask(id, boss).RoundSetJson, boss.RandomWeight);
                    if (info != null) id = info.Id;
                }
            }

            if (info == null)
            {
                problem ??= "it couldn't be added";
                ModHelper.Warning<CustomBossChallenge>($"The boss {name} of {source} is not added: {problem}");
                Refuse(boss, problem);
                return false;
            }

            boss.SetRegistered(info.Id);
            definitions[info.Id] = boss;
            TierLook.SetOwnTheme(info.Name, boss.ExtraTierColours);
            BodyColours.Set(info.Name, false, boss.BodyColours);
            BodyColours.Set(info.Name, true, boss.EliteBodyColours);
            ModHelper.Msg<CustomBossChallenge>($"Added the boss {info.Name} of {source}, made from {info.Host}");
            // Only its author can do something about it, and has a Debug build
            if (IsDebugBuild(boss.GetType().Assembly) && ApiUse.Problem(boss.GetType().Assembly, boss.MinCbcVersion, ApiUse.Members) is { } old)
            {
                ModHelper.Warning<CustomBossChallenge>($"The boss {info.Name}: {old}");
            }

            return true;
        }
        catch (Exception e)
        {
            ModHelper.Warning<CustomBossChallenge>($"The boss {name} of {source} is not added: {e}");
            Refuse(boss, e.Message);
            return false;
        }
    }

    private static bool IsDebugBuild(System.Reflection.Assembly mod) =>
        // This repository's own test boss is always built with the newest
        mod.GetName().Name?.StartsWith(nameof(CustomBossChallenge)) == false &&
        System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Diagnostics.DebuggableAttribute>(mod) is {IsJITOptimizerDisabled: true};

    /// <summary>Tells a boss that wasn't added why, for <see cref="ModCustomBoss.RegistrationProblem"/></summary>
    private static void Refuse(IBossDefinition boss, string problem)
    {
        try
        {
            boss.SetRefused(problem);
        }
        catch (Exception)
        {
            // A boss that throws everywhere is told nothing
        }
    }

    internal IBossDefinition? Find(BossType boss) => DefinitionOverride?.Invoke(boss) ?? definitions.GetValueOrDefault(boss);

    /// <summary>The definition to ask about <paramref name="id"/> (<paramref name="added"/>, unless a test swapped it)</summary>
    private IBossDefinition Ask(BossType id, IBossDefinition added) => DefinitionOverride?.Invoke(id) ?? added;

    private static string? RoundsProblem(string json)
    {
        try
        {
            var rounds = ChimpsRoundSet.Parse(json);
            return rounds.Count == 0 ? "its round set has no rounds" : null;
        }
        catch (Exception e)
        {
            return $"its round set can't be read: {e.Message}";
        }
    }

    /// <summary>
    /// What stops the setup being played because of the mod bosses it has, or null: a boss that isn't available stops it
    /// (with the boss's own text when it has one), and so does a problem the boss gives with its own check. One whose check
    /// throws stops it too, and is logged.
    /// </summary>
    internal static string? ProblemOf(BossOptions options, string? mode) => Default.Problem(options, mode);

    internal string? Problem(BossOptions options, string? mode = null)
    {
        var setup = new BossSetup(options, mode);
        foreach (var boss in registry.Ids)
        {
            if (!registry.IsMod(boss) || !options.Uses(boss)) continue;

            var name = registry.Name(boss);
            string? own;
            try
            {
                own = Find(boss)?.SetupProblem(setup);
            }
            catch (Exception e)
            {
                ModHelper.Warning<CustomBossChallenge>($"The setup check of the boss {name} failed: {e}");
                return Menus.Texts.ModBossMissing.T(name);
            }

            if (!registry.IsAvailable(boss)) return own ?? Menus.Texts.ModBossMissing.T(name);
            if (own != null) return own;
        }

        return null;
    }

    /// <summary>
    /// Adds the models of every boss to a game model, whether or not it can be picked now: the Boss Creator reads the
    /// models, and a boss switched on at the main menu has to have them. One that throws is logged and skipped, and is not
    /// available (not in the lists or Random, and a setup with it can't be played) until adding its models works, so no
    /// match starts without its boss (#390).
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
                withoutModels.Remove(id);
            }
            catch (Exception e)
            {
                withoutModels.Add(id);
                ModHelper.Warning<CustomBossChallenge>(
                    $"Couldn't add the models of the boss {registry.Name(id)}, so it can't be played: {e}");
            }
        }

        return added;
    }
}
