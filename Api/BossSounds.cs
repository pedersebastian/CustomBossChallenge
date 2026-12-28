using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Audio;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Unity;
using Il2CppNinjaKiwi.Common.ResourceUtils;

namespace CustomBossChallenge.Api;

/// <summary>
/// The game's own sounds, found by the names they have on the tower or bloon that makes them, so a boss needs no files of its own and
/// they follow the player's volume. A name that an update of the game takes away is silent, and said once in the log.
/// </summary>
internal static class BossSounds
{
    private const string Prefix = "SoundModel_";

    /// <summary>How many of one sound play at once: many towers may be hit at the same moment</summary>
    private const int AtOnce = 2;

    private static readonly Dictionary<string, (string Name, AudioClipReference Clip)[]> Known = [];
    private static readonly HashSet<string> Missing = [];
    private static readonly Random Pick = new();

    /// <summary>How many were played, for tests</summary>
    internal static int Played { get; private set; }

    /// <summary>The names of the sounds a tower or bloon has, or null when there is no such tower or bloon</summary>
    internal static IReadOnlyList<string>? Names(string from) =>
        Of(from) is { } sounds ? sounds.Select(sound => sound.Name).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray() : null;

    internal static bool Play(string from, string name, float volume)
    {
        var fitting = string.IsNullOrEmpty(from)
            ? []
            : Of(from)?.Where(sound => sound.Name.StartsWith(name ?? "", StringComparison.OrdinalIgnoreCase)).ToArray() ?? [];
        if (fitting.Length == 0)
        {
            if (Missing.Add($"{from}/{name}"))
                ModHelper.Warning<CustomBossChallenge>($"A boss asked for the sound {name} of {from}, which the game hasn't got. \"boss sounds {from}\" in the console lists them.");
            return false;
        }

        return Play(fitting[Pick.Next(fitting.Length)].Clip, name, volume);
    }

    internal static bool Play(AudioClipReference? clip, string group, float volume)
    {
        // Not "== null": the game's references have an operator of their own
        if (clip is null || !(volume > 0) || Game.instance?.audioFactory is not { } audio) return false;
        audio.PlaySound(clip, "CustomBoss" + group, AtOnce, Math.Min(volume, 1));
        Played++;
        return true;
    }

    private static (string Name, AudioClipReference Clip)[]? Of(string from)
    {
        if (Known.TryGetValue(from, out var known)) return known;
        var game = Game.instance?.model;
        if (game == null) return null;
        if (game.towers.FirstOrDefault(tower => tower.name == from) is { } owner)
        {
            return Known[from] = owner.GetDescendants<SoundModel>().ToList().Where(sound => sound.assetId is not null)
                .Select(sound => (sound.name.StartsWith(Prefix) ? sound.name[Prefix.Length..] : sound.name, sound.assetId)).ToArray();
        }

        return game.DoesBloonExist(from) ? Known[from] = OfBloon(game.GetBloon(from)).Where(sound => sound.Clip is not null).ToArray() : null;
    }

    /// <summary>A bloon's sounds have no names in the game: they get those of what makes them</summary>
    private static IEnumerable<(string Name, AudioClipReference Clip)> OfBloon(BloonModel bloon)
    {
        foreach (var on in bloon.GetBehaviors<CreateSoundOnSpawnBloonModel>()) yield return ("Spawn", on.sound);
        foreach (var on in bloon.GetBehaviors<PopEffectModel>())
        {
            foreach (var pop in new[] {on.soundEffect1Id, on.soundEffect2Id, on.soundEffect3Id, on.soundEffect4Id}) yield return ("Pop", pop);
        }

        foreach (var on in bloon.GetBehaviors<CreateSoundOnDamageBloonModel>())
        foreach (var sound in on.sounds) yield return ("Damage", sound);
        foreach (var on in bloon.GetBehaviors<CreateSoundOnDamageArmourModel>())
        foreach (var sound in on.sounds) yield return ("DamageArmour", sound);
        foreach (var on in bloon.GetBehaviors<CreateSoundOnBreakArmourModel>())
        foreach (var sound in on.sounds) yield return ("BreakArmour", sound);
        // What a boss does at its skulls and in between, by the game's name for the action
        foreach (var on in bloon.GetBehaviors<CreateSoundOnActionModel>())
        foreach (var sound in on.sounds) yield return (on.actionId, sound);
        foreach (var on in bloon.GetBehaviors<SetInvulnerableActionModel>())
        {
            if (on.set) yield return ("Invulnerable", on.sound);
        }
    }
}
