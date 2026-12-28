using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Triggers;
using Il2CppAssets.Scripts.Models.Effects;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace CustomBossChallenge.Api;

/// <summary>
/// Building a boss's models, in <see cref="ModCustomBoss.CreateModels"/>, <see cref="ModCustomBoss.AddToGameModel"/> and
/// <see cref="ModCustomBoss.ChangeExtraTier"/>: a bloon of your own, a tag, skulls the boss stops at, and taking away what
/// the host does. Each does the whole of something that takes several fields or models to get right. Since CBC 2.19.0: set
/// <see cref="ModCustomBoss.MinCbcVersion"/> when you use it.
/// </summary>
public static class BossModels
{
    /// <summary>
    /// A copy of one of the game's bloons with an id of your own, such as a minion made from a Ceramic: change it, and give it
    /// to <see cref="ModCustomBoss.AddModel"/>. Start <paramref name="id"/> with your <see cref="ModCustomBoss.BossName"/>. The
    /// bloons inside it are the original's: <c>RemoveAllChildren</c> takes them out.
    /// </summary>
    /// <exception cref="ArgumentException">The game has no bloon <paramref name="from"/></exception>
    public static BloonModel Copy(GameModel gameModel, string from, string id)
    {
        if (!gameModel.DoesBloonExist(from)) throw new ArgumentException($"The game has no bloon {from} to make {id} from", nameof(from));
        var model = gameModel.GetBloon(from).Clone().Cast<BloonModel>();
        // The game reads the id from all three
        model.id = model.name = model._name = id;
        return model;
    }

    /// <summary>Sets how fast the bloon is, in both of the fields the game has for it. A Red Bloon has 25, a ZOMG 4.5.</summary>
    public static void SetSpeed(BloonModel model, float speed)
    {
        model.speed = speed;
        model.speedFrames = speed / BossTimer.FramesPerSecond;
    }

    /// <summary>
    /// Colours a bloon, to tell your minions from the round's: its own picture multiplied by <paramref name="color"/>, so white changes
    /// nothing and a light bloon takes it best. For what a bloon of the game looks like, not for a boss with a body of its own.
    /// </summary>
    public static void Tint(BloonModel model, UnityEngine.Color color)
    {
        model.RemoveBehaviors<ColorModel>();
        model.AddBehavior(new ColorModel("CbcTint", color.r, color.g, color.b, color.a));
    }

    /// <summary>
    /// Gives the model a tag, such as the one <see cref="BossModelContext.AddDamageModifierForTag"/> looks for, unless it has
    /// it already
    /// </summary>
    public static void AddTag(BloonModel model, string tag)
    {
        var tags = model.tags?.ToArray() ?? [];
        if (tags.Contains(tag)) return;
        model.tags = new Il2CppStringArray(tags.Append(tag).ToArray());
        // The game keeps the tags as bits too, and makes those again when this is off
        model.typedTagsBitmaskInitialized = false;
    }

    /// <summary>
    /// Replaces the model's behaviours of a type with copies of another model's: <c>CopyBehaviors&lt;PopEffectModel&gt;(model,
    /// gameModel.GetBloon("Zomg"))</c> makes it pop like a ZOMG. None there takes them away here.
    /// </summary>
    /// <returns>How many it has now</returns>
    public static int CopyBehaviors<T>(BloonModel to, BloonModel from) where T : Model
    {
        // The list first: the two may be the same model
        var theirs = from.GetBehaviors<T>().ToList().Select(behavior => behavior.Clone().Cast<T>()).ToList();
        to.RemoveBehaviors<T>();
        foreach (var behavior in theirs) to.AddBehavior(behavior);
        return theirs.Count;
    }

    /// <summary>
    /// The boss pops, is hit and arrives with the effects and sounds of another bloon, such as <c>"Zomg"</c>, and the host's
    /// death animation goes. For a boss that is not to sound like its host.
    /// </summary>
    /// <returns>Whether the game has that bloon; nothing is changed when not</returns>
    public static bool SoundLike(BloonModel model, GameModel gameModel, string bloon)
    {
        if (!gameModel.DoesBloonExist(bloon)) return false;
        var other = gameModel.GetBloon(bloon);
        model.RemoveBehaviors<SpawnDeathAnimModel>();
        CopyBehaviors<PopEffectModel>(model, other);
        CopyBehaviors<CreateSoundOnDamageBloonModel>(model, other);
        CopyBehaviors<CreateSoundOnSpawnBloonModel>(model, other);
        return true;
    }

    /// <summary>
    /// Takes away what the host does by itself: its skulls and their actions, its timers, and the zones, scripts and
    /// immunities of the game's own bosses. What is left walks, can be hurt, and looks and sounds as before. Put skulls back with
    /// <see cref="SetSkulls"/>, or the boss has none and <see cref="ModCustomBoss.OnSkull"/> is never called.
    /// </summary>
    /// <returns>How many behaviours were taken away</returns>
    public static int RemoveHostAbilities(BloonModel model)
    {
        var before = model.behaviors?.Length ?? 0;
        model.RemoveBehaviors<BloonBehaviorTriggerModel>();
        model.RemoveBehaviors<BloonBehaviorActionModel>();
        model.RemoveBehaviors<LychBossSuperScriptModel>();
        model.RemoveBehaviors<PhayzeBehaviorModel>();
        model.RemoveBehaviors<ApplyTowerSetImmunityModel>();
        model.RemoveBehaviors<DamageReductionModel>();
        model.RemoveBehaviors<WorthReductionModel>();
        model.RemoveBehaviors<RangeReductionZoneModel>();
        model.RemoveBehaviors<AbilityCooldownZoneModel>();
        model.RemoveBehaviors<BuffBloonSpeedModel>();
        return before - (model.behaviors?.Length ?? 0);
    }

    private const string SkullOn = "CbcSkullInvulnerable", SkullOff = "CbcSkullVulnerable", SkullWait = "CbcSkullWait";

    /// <summary>
    /// Gives the boss skulls at these shares of its health, such as <c>0.75f, 0.5f, 0.25f</c>, in place of the ones it has.
    /// As with the game's own bosses, no hit takes it past the next skull. At each one it can't be hurt for
    /// <paramref name="invulnerableSeconds"/> (0 for not at all), with the game's sound for it. What else happens there
    /// is <see cref="ModCustomBoss.OnSkull"/>'s. The setup of a game can still change how many skulls there are and where.
    /// </summary>
    /// <param name="model">The boss tier, usually after <see cref="RemoveHostAbilities"/></param>
    /// <param name="gameModel">The game model the tier is made for</param>
    /// <param name="shares">Shares of its health, between 0 and 1, in any order</param>
    /// <param name="invulnerableSeconds">How long it can't be hurt at each skull</param>
    /// <exception cref="ArgumentException">A share isn't between 0 and 1</exception>
    public static void SetSkulls(BloonModel model, GameModel gameModel, IReadOnlyList<float> shares, float invulnerableSeconds)
    {
        var skulls = shares.Distinct().OrderByDescending(share => share).ToArray();
        if (skulls.Any(share => !(share > 0 && share < 1)))
        {
            throw new ArgumentException($"A skull is a share of the health between 0 and 1: {string.Join(", ", skulls)}", nameof(shares));
        }

        model.RemoveBehaviors<HealthPercentTriggerModel>();
        foreach (var old in model.GetBehaviors<BloonBehaviorActionModel>().ToList())
        {
            if (old.actionId is SkullOn or SkullOff or SkullWait) model.RemoveBehavior(old);
        }

        if (skulls.Length == 0) return;

        var actions = new List<string>();
        if (invulnerableSeconds > 0)
        {
            var (on, off) = Invulnerability(gameModel);
            on.actionId = SkullOn;
            off.actionId = SkullOff;
            model.AddBehavior(on);
            model.AddBehavior(new WaitForSecondsActionModel(SkullWait, invulnerableSeconds, SkullWait, new Il2CppStringArray(new[] {SkullOff})));
            model.AddBehavior(off);
            actions.AddRange([SkullOn, SkullWait]);
        }

        model.AddBehavior(new HealthPercentTriggerModel("CbcSkulls", false, new Il2CppStructArray<float>(skulls),
            new Il2CppStringArray(actions.ToArray()), true));
    }

    /// <summary>
    /// The two actions that make a boss unhurtable and hurtable again: Blastapopoulos's, which have the game's sound, or
    /// silent ones if a game update took those away
    /// </summary>
    private static (SetInvulnerableActionModel On, SetInvulnerableActionModel Off) Invulnerability(GameModel gameModel)
    {
        var actions = gameModel.DoesBloonExist("Blastapopoulos1")
            ? gameModel.GetBloon("Blastapopoulos1").GetBehaviors<SetInvulnerableActionModel>().ToList()
            : [];
        return (Make(actions.FirstOrDefault(action => action.set), true), Make(actions.FirstOrDefault(action => !action.set), false));

        static SetInvulnerableActionModel Make(SetInvulnerableActionModel? from, bool set) =>
            from?.Clone().Cast<SetInvulnerableActionModel>() ??
            new SetInvulnerableActionModel(set ? SkullOn : SkullOff, set ? SkullOn : SkullOff, set, new Il2CppNinjaKiwi.Common.ResourceUtils.AudioClipReference());
    }
}
