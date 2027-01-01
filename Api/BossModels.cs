using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Config;
using Il2Cpp;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Triggers;
using Il2CppAssets.Scripts.Models.Effects;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace CustomBossChallenge.Api;

/// <summary>An ability of one of the game's bosses that <see cref="BossModels.LendAbility"/> gives to yours. Since CBC 2.20.0.</summary>
public enum HostAbility
{
    /// <summary>Vortex's: at a skull the towers near the boss are stunned and can't be sold. Since CBC 2.20.0.</summary>
    VortexStun,

    /// <summary>
    /// Phayze's shield, up again at each skull. Any tower can break it: that Phayze is camo behind it doesn't come with it, see
    /// <see cref="BossModels.SetProperties"/>. Since CBC 2.20.0.
    /// </summary>
    PhayzeShield,

    /// <summary>
    /// Dreadbloon's: armour, new at each skull, and a class of towers that does nothing to the boss until the next skull, also when
    /// the armour is broken. Since CBC 2.20.0.
    /// </summary>
    DreadbloonArmour
}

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

    /// <summary>
    /// What the bloon is immune to, as a Lead or a Purple Bloon is: <c>BloonProperties.Lead</c>, several with <c>|</c>, or
    /// <c>BloonProperties.None</c> for nothing, also not what the host has (Dreadbloon is lead, Blastapopoulos purple). With
    /// <paramref name="camo"/> only towers that see camo hit it. A setup may leave the player without a tower that can hurt it:
    /// say so in <see cref="ModCustomBoss.SetupProblem"/>. Since CBC 2.20.0.
    /// </summary>
    public static void SetProperties(BloonModel model, BloonProperties properties, bool camo = false)
    {
        model.bloonProperties = properties;
        model.isCamo = camo;
        if (camo) AddTag(model, "Camo");
        else RemoveTag(model, "Camo");
    }

    private static void RemoveTag(BloonModel model, string tag)
    {
        var tags = model.tags?.ToArray() ?? [];
        if (!tags.Contains(tag)) return;
        model.tags = new Il2CppStringArray(tags.Where(other => other != tag).ToArray());
        model.typedTagsBitmaskInitialized = false;
    }

    /// <summary>
    /// A copy of one of the game's bosses, or of a tier of yours, that is an ordinary bloon: the boss can send it in with
    /// <see cref="BossContext.SpawnOwned"/>, and it isn't a tier and has no health bar. Like any bloon it keeps the round from ending, and the match from being won, until it is gone. It keeps what it does at
    /// its skulls and by its timers; <see cref="RemoveHostAbilities"/> takes that away. Give it to
    /// <see cref="ModCustomBoss.AddModel"/>, and list its id in <see cref="ModCustomBoss.OwnedBloonIds"/>. Since CBC 2.20.0.
    /// </summary>
    /// <param name="gameModel">The game model it is for</param>
    /// <param name="from">The boss and its tier, such as <c>"Vortex1"</c> or <c>"LychElite2"</c></param>
    /// <param name="id">Its own id, which starts with your <see cref="ModCustomBoss.BossName"/> and doesn't end with a digit, as a tier's does</param>
    /// <param name="health">Its health; a boss's own is far too much for a helper. A shield and armour it has are made smaller with it. The player's Boss Health doesn't count for it.</param>
    /// <param name="size">How big it is, 0.5 for half</param>
    /// <exception cref="ArgumentException">The game has no such boss, it is Diamondback, whose body is bloons of their own, or the id could be a tier's</exception>
    public static BloonModel CopyBoss(GameModel gameModel, string from, string id, int health, float size = 0.5f)
    {
        if (id.Length == 0 || id[^1] is >= '0' and <= '9') throw new ArgumentException($"{id} ends with a digit, as the id of a boss's tier does", nameof(id));
        // Its body is bloons of the game's own, which would come in as they are
        if (from.StartsWith("Diamondback", StringComparison.Ordinal)) throw new ArgumentException("Diamondback can't be copied: its body is bloons of their own", nameof(from));
        var model = Copy(gameModel, from, id);
        if (!model.isBoss) throw new ArgumentException($"{from} is not a boss: use {nameof(Copy)}", nameof(from));
        model.isBoss = false;
        RemoveTag(model, "Boss");
        // Dreadbloon's: what has it gets the health of the player's Boss Health, as its rock bloons do
        RemoveTag(model, "Rock");
        // Its shield and armour are made for the health it had
        ScaleShields(model, Math.Max(1, health) / (float) Math.Max(1, model.maxHealth));
        model.maxHealth = Math.Max(1, health);
        // A boss's own ends the game
        model.leakDamage = CopiedBossLeakDamage;
        model.ResetTotalLeakDamage();
        model.radius *= size;
        Sizes[id] = size;
        return model;
    }

    /// <summary>
    /// The sizes of the copies by id. A bloon's model has none that the game draws it by (DisplayModel.scale does nothing for a boss), so
    /// each bloon is given it, see <see cref="OwnedBloons"/>. The models are made anew for every match, and with them this.
    /// </summary>
    private static readonly Dictionary<string, float> Sizes = [];

    /// <summary>How big a bloon of this id is to be, or null for as the game has it</summary>
    internal static float? SizeOf(string id) => Sizes.TryGetValue(id, out var size) ? size : null;

    private const float CopiedBossLeakDamage = 100;

    private static void ScaleShields(BloonModel model, float by)
    {
        foreach (var shield in model.GetBehaviors<GenerateShieldActionModel>()) shield.amount *= by;
        foreach (var armour in model.GetBehaviors<GenerateArmourActionModel>()) armour.amount *= by;
    }

    /// <summary>What the names of lent actions begin with, so they are told from the host's own of the same name</summary>
    private const string Lent = "CbcLent";

    private static (string Boss, string[] Actions) ActionsOf(HostAbility ability) => ability switch
    {
        HostAbility.VortexStun => ("Vortex", ["StunTowers", "CreateStunEffect", "PlayStunSound"]),
        HostAbility.PhayzeShield => ("Phayze", ["CamoShield", "ReArmourSound"]),
        HostAbility.DreadbloonArmour => ("Dreadbloon", ["GenerateArmour", "ApplyImmunity", "PlayReArmourSound"]),
        _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, "No such ability")
    };

    /// <summary>
    /// Gives the boss an ability of one of the game's bosses, which the game then does by itself at each of the boss's skulls;
    /// a shield and armour are there from its arrival too. A boss without skulls gets the owner's, at 75, 50 and 25 % of its
    /// health. After <see cref="RemoveHostAbilities"/>, which would take it away; <see cref="SetSkulls"/> can come before or after.
    /// Since CBC 2.20.0.
    /// </summary>
    /// <param name="model">The boss tier</param>
    /// <param name="gameModel">The game model the tier is made for</param>
    /// <param name="ability">What it gets</param>
    /// <param name="tier">As strong as the owner's in this tier, 1 to 5</param>
    /// <param name="elite">Whether as the owner's Elite</param>
    /// <param name="healthShare">How much shield or armour, as a share of this model's health: 0.1 for a tenth. 0 for as much
    /// as the owner has, which can be more than all the health of a small boss. Nothing for a stun.</param>
    /// <returns>Whether the game has it and the boss got it; false too when it has it already</returns>
    public static bool LendAbility(BloonModel model, GameModel gameModel, HostAbility ability, int tier, bool elite = false, float healthShare = 0)
    {
        var (owner, names) = ActionsOf(ability);
        var from = owner + (elite ? "Elite" : "") + Math.Clamp(tier, 1, 5);
        if (!gameModel.DoesBloonExist(from)) return false;
        var donor = gameModel.GetBloon(from);
        var has = model.GetBehaviors<BloonBehaviorActionModel>().Select(action => action.actionId).ToHashSet();
        if (has.Contains(Lent + names[0])) return false;
        // Duplicates first: the two may be the same model
        var actions = donor.GetBehaviors<BloonBehaviorActionModel>().ToList().Where(action => names.Contains(action.actionId))
            .Select(action => action.Clone().Cast<BloonBehaviorActionModel>()).ToList();
        if (actions.All(action => action.actionId != names[0])) return false;

        foreach (var action in actions)
        {
            action.actionId = Lent + action.actionId;
            if (healthShare > 0)
            {
                if (action.Is<GenerateShieldActionModel>(out var shield)) shield.amount = model.maxHealth * healthShare;
                else if (action.Is<GenerateArmourActionModel>(out var armour)) armour.amount = model.maxHealth * healthShare;
            }

            model.AddBehavior(action);
        }

        var ids = actions.Select(action => action.actionId).ToArray();
        if (SkullTrigger(model) is { } own) own.actionIds = new Il2CppStringArray((own.actionIds?.ToArray() ?? []).Concat(ids).ToArray());
        else if (SkullTrigger(donor) is { } theirs)
        {
            var trigger = theirs.Clone().Cast<HealthPercentTriggerModel>();
            trigger.actionIds = new Il2CppStringArray(ids);
            model.AddBehavior(trigger);
        }

        FitSkulls(model);
        return true;
    }

    /// <summary>The trigger of a model's skulls, not the one Bloonarius bleeds at every hundredth by</summary>
    private static HealthPercentTriggerModel? SkullTrigger(BloonModel model) =>
        model.GetBehaviors<HealthPercentTriggerModel>().FirstOrDefault(trigger => !trigger.repeatFirst);

    /// <summary>Lent armour has a class of towers for each skull, and the owner may have had fewer skulls</summary>
    private static void FitSkulls(BloonModel model)
    {
        if (SkullTrigger(model)?.percentageValues is { } skulls) SkullModifier.FitPerSkullValues(model, skulls.Length);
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

        // What LendAbility gave it goes on at the new skulls
        var actions = model.GetBehaviors<BloonBehaviorActionModel>().Select(action => action.actionId)
            .Where(id => id?.StartsWith(Lent, StringComparison.Ordinal) == true).Distinct().ToList();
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
        FitSkulls(model);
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
