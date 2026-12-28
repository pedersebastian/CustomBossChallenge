using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2Cpp;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using UnityEngine;

namespace CustomBossChallenge.Visuals;

/// <summary>
/// The music of a boss mod's own (<see cref="ModCustomBoss.Music"/>), in place of its host's while the boss is on the map. The game does
/// the rest itself, as for its own bosses' music: it fades from the map's music and back, plays the track again when it is over, and
/// heeds the player's volume. Mod Helper has read the file when the mod was loaded, so nothing is loaded in a match.
/// </summary>
internal static class BossMusic
{
    private static readonly HashSet<string> Missing = [];

    /// <summary>The boss that has arrived, its tier, and the track its hooks have changed to</summary>
    private static (BossType Boss, bool Elite, int Tier)? arrived;

    private static string? changed;

    private static InGameMusicFactory? Factory => Game.instance?.audioFactory?.musicFactory;

    /// <summary>What is played while a boss is on the map: the name of a mod's own track, or else the game's name for its own. Null for the map's music.</summary>
    internal static string? Now
    {
        get
        {
            if (Factory is not {BossMusicIsPlaying: true} || Game.instance.audioFactory.musicAudioSource is not { } source || source.clip == null) return null;
            var clip = source.clip;
            if (arrived is not { } boss || BossApi.DefinitionOf(boss.Boss) is not { } mod) return clip.name;
            return mod.OwnAudioNames.FirstOrDefault(name => mod.OwnAudio(name) is { } own && own.Pointer == clip.Pointer) ?? clip.name;
        }
    }

    /// <summary>A tier's boss is about to come, before the game picks its music</summary>
    internal static void Arrives(BossType boss, bool elite, int tier)
    {
        arrived = (boss, elite, tier);
        changed = null;
    }

    /// <summary>
    /// Each frame: a boss that was on the map already in a continued game or after a retry never arrived in this match, and has its music too
    /// </summary>
    internal static void Step((BossType Boss, int Tier, bool Elite)? onMap)
    {
        if (arrived != null || onMap is not { } there || Factory is not {BossMusicIsPlaying: true} factory) return;
        Arrives(there.Boss, there.Elite, there.Tier);
        if (TrackOf(there.Boss, there.Elite, there.Tier) != null) StartAgain(factory);
    }

    internal static void Clear()
    {
        arrived = null;
        changed = null;
    }

    /// <summary>
    /// The game has started the host's track, which it finds by its name in the jukebox: the boss's own takes its place, when it has one.
    /// The game starts one again when as long as the track lasts has gone.
    /// </summary>
    internal static void Started(InGameMusicFactory factory)
    {
        if (arrived is not { } boss || TrackOf(boss.Boss, boss.Elite, boss.Tier) is not { } clip) return;
        // The game lets what is heard fade out before it starts the host's, and wouldn't start another meanwhile
        factory.audioFactory.StopMusic();
        factory.audioFactory.PlayMusic(clip);
        factory.currentTrackLength = clip.length;
    }

    /// <summary>Changes the track while the boss is on the map; null for the one it came with</summary>
    internal static bool Change(BossType boss, string? track)
    {
        if (arrived is not { } now || now.Boss != boss || Factory is not {BossMusicIsPlaying: true} factory) return false;
        if (track != null && Named(boss, track) == null) return false;
        if (track == changed) return true;
        changed = track;
        StartAgain(factory);
        return true;
    }

    /// <summary>At once, as nothing makes the game let a boss's track fade while the boss is there</summary>
    private static void StartAgain(InGameMusicFactory factory)
    {
        factory.audioFactory.StopMusic();
        factory.PlayNewTrack(true);
    }

    /// <summary>What is wrong with the track a boss names, or null</summary>
    internal static string? Problem(ModCustomBoss boss, bool elite, int tier)
    {
        var track = boss.Music(tier, elite);
        return track == null || boss.OwnAudio(track) != null ? null : Unknown(boss, track);
    }

    private static AudioClip? TrackOf(BossType boss, bool elite, int tier)
    {
        if (!BossList.IsModBoss(boss) || BossApi.DefinitionOf(boss) is not { } mod) return null;
        var track = changed;
        if (track == null) BossHooks.Guard(mod.BossName, nameof(ModCustomBoss.Music), () => track = mod.Music(tier, elite));
        return track == null ? null : Named(boss, track);
    }

    private static AudioClip? Named(BossType boss, string track)
    {
        if (BossApi.DefinitionOf(boss) is not { } mod) return null;
        if (mod.OwnAudio(track) is { } clip) return clip;
        if (Missing.Add($"{boss}/{track}")) ModHelper.Warning<CustomBossChallenge>(Unknown(mod, track));
        return null;
    }

    private static string Unknown(ModCustomBoss boss, string track) =>
        $"{boss.BossName} asks for the music \"{track}\", which its mod hasn't got. " + (boss.OwnAudioNames is {Count: > 0} names
            ? $"It has {string.Join(", ", names)}"
            : "It has no sound files");
}
