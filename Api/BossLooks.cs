using System;
using System.Collections.Generic;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using UnityEngine.UI;

namespace CustomBossChallenge.Api;

/// <summary>
/// Asks the mod bosses how to look (#372): their portraits, map looks, per-frame visuals and screens. Like
/// <see cref="BossHooks"/> every call into a boss is guarded and an exception is logged once for the boss and the call,
/// without stopping the others. A match without a mod boss has nothing to call, so a frame costs one empty loop.
/// </summary>
internal static class BossLooks
{
    private sealed class Entry(BossType id, string name, IBossPresentation looks)
    {
        public readonly BossType Id = id;
        public readonly string Name = name;
        public readonly IBossPresentation Looks = looks;
        public readonly string Key = "Look " + name;
        public readonly BossFrameContext Frame = new() {Boss = id};
        public readonly HookFailures Failures = new();

        /// <summary>When its match ended, as a <see cref="System.Diagnostics.Stopwatch"/> timestamp</summary>
        public long EndedAt;
    }

    /// <summary>
    /// How long a boss gets frames after its match at most (#419). One that still says it is busy then is let go, and its
    /// look is taken away.
    /// </summary>
    internal static TimeSpan LingerLimit { get; set; } = TimeSpan.FromSeconds(30);

    private static Entry[] inMatch = [];
    private static readonly List<Entry> Lingering = new();
    private static readonly HashSet<string> Told = new();

    private static readonly BossMapContext MapContext = new();
    private static readonly BossScreenContext ScreenContext = new();

    /// <summary>
    /// Tests only: a look to ask for a boss in place of its own, so a stub can give a real boss a look without a boss of its
    /// own on the list. Put back to null afterwards.
    /// </summary>
    internal static Func<BossType, IBossPresentation?>? Override { get; set; }

    private static IBossPresentation? LooksOf(BossType boss) =>
        Override?.Invoke(boss) ?? BossApi.Default.Find(boss) as IBossPresentation;

    /// <summary>A match starts: the bosses of the setup get a frame each from now on</summary>
    internal static void BeginMatch(BossOptions? options)
    {
        EndMatch();
        if (options == null) return;
        var found = new List<Entry>();
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || !options.Uses(boss) || LooksOf(boss) is not { } looks) continue;
            found.Add(new Entry(boss, BossList.Name(boss), looks));
        }

        inMatch = found.ToArray();
        // The new match's entry for a boss takes over from what the last match left of it
        foreach (var entry in inMatch)
        {
            entry.Frame.Setup = new BossSetup(options, InGameData.CurrentGame?.selectedMode);
            Lingering.RemoveAll(old => old.Id == entry.Id);
        }
    }

    /// <summary>
    /// The match is over: its bosses get frames until they say they have put everything away (a payout still flying, a look
    /// still on the map)
    /// </summary>
    internal static void EndMatch()
    {
        foreach (var entry in inMatch)
        {
            entry.Frame.InMatch = false;
            entry.Frame.Setup = null;
            entry.Frame.Tier = 0;
            entry.Frame.Elite = false;
            entry.EndedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            Lingering.Add(entry);
        }

        inMatch = [];
    }

    /// <summary>The bosses that are in the match now, for the tests</summary>
    internal static int InMatchCount => inMatch.Length;

    /// <summary>The bosses that still get frames after their match, for the tests</summary>
    internal static int LingeringCount => Lingering.Count;

    /// <summary>One frame of the game's update; each boss has its time counted like the hooks'</summary>
    internal static void Update()
    {
        var bosses = inMatch;
        for (var i = 0; i < bosses.Length; i++)
        {
            var own = BossHooks.OnMap is { } there && there.Boss == bosses[i].Id ? there : default;
            bosses[i].Frame.InMatch = true;
            bosses[i].Frame.Tier = own.Tier;
            bosses[i].Frame.Elite = own.Elite;
            Frame(bosses[i]);
        }

        for (var i = Lingering.Count - 1; i >= 0; i--)
        {
            var entry = Lingering[i];
            if (TimeSpan.FromSeconds((System.Diagnostics.Stopwatch.GetTimestamp() - entry.EndedAt) / (double) System.Diagnostics.Stopwatch.Frequency) > LingerLimit)
            {
                Lingering.RemoveAt(i);
                ModHelper.Warning<CustomBossChallenge>(
                    $"The boss {entry.Name} was still busy {LingerLimit.TotalSeconds:0}s after its match: its look is taken away and it gets no more frames");
                Hide(entry.Name, entry.Looks);
                continue;
            }
            if (!Frame(entry)) Lingering.RemoveAt(i);
        }
    }

    /// <summary>Whether the boss says it is busy; one that throws is not</summary>
    private static bool Frame(Entry entry)
    {
        if (entry.Failures.Stopped) return false;
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var busy = false;
        HookTrace.Count(entry.Name, nameof(IBossPresentation.OnUpdate), entry.Frame.Tier);
        try
        {
            busy = entry.Looks.OnUpdate(entry.Frame);
            entry.Failures.Succeeded();
        }
        catch (Exception e)
        {
            Tell(entry.Name, nameof(IBossPresentation.OnUpdate), e);
            if (entry.Failures.Failed())
            {
                ModHelper.Warning<CustomBossChallenge>(
                    $"The boss {entry.Name} failed in OnUpdate {HookFailures.Limit} frames in a row: not called again in this match");
            }
        }

        CustomBossChallenge.UpdateTicks[entry.Key] = (CustomBossChallenge.UpdateTicks.TryGetValue(entry.Key, out var ticks) ? ticks : 0) +
                                                     System.Diagnostics.Stopwatch.GetTimestamp() - start;
        return busy;
    }

    /// <summary>The main menu is up: every boss that was added is told, available or not, to load what it needs</summary>
    internal static void MainMenu()
    {
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || LooksOf(boss) is not { } looks) continue;
            HookTrace.Count(BossList.Name(boss), nameof(IBossPresentation.OnMainMenu));
            try
            {
                looks.OnMainMenu();
            }
            catch (Exception e)
            {
                Tell(BossList.Name(boss), nameof(IBossPresentation.OnMainMenu), e);
            }
        }
    }

    /// <summary>The boss's portrait sprite, or null for its host's: a boss that gives none, or throws, or gives nothing</summary>
    internal static string? Portrait(BossType boss, bool elite)
    {
        if (!BossList.IsModBoss(boss) || LooksOf(boss) is not { } looks) return null;
        try
        {
            return looks.PortraitSprite(elite) is {Length: > 0} sprite
                ? sprite
                : Visuals.BodyPortraits.Of(boss, elite, Menus.BossEditorSection.Portrait(BossList.Host(boss), elite));
        }
        catch (Exception e)
        {
            Tell(BossList.Name(boss), nameof(IBossPresentation.PortraitSprite), e);
            return null;
        }
    }

    /// <summary>The boss's icon for the boss panel, or null for its host's</summary>
    internal static string? HudIcon(BossType boss, bool elite)
    {
        if (!BossList.IsModBoss(boss) || LooksOf(boss) is not { } looks) return null;
        try
        {
            return looks.HudIconSprite(elite) is {Length: > 0} sprite
                ? sprite
                : Visuals.BodyPortraits.Of(boss, elite, Visuals.BossHud.HudIcon(BossList.Host(boss), elite));
        }
        catch (Exception e)
        {
            Tell(BossList.Name(boss), nameof(IBossPresentation.HudIconSprite), e);
            return null;
        }
    }

    /// <summary>
    /// Shows the boss's own look on the map, after taking every other mod boss's away. False when the boss has none (or it
    /// threw), which leaves the host's effects to the caller.
    /// </summary>
    internal static bool ShowMapLook(BossType boss, Transform map, GameObject[] effects, string trackSuffix)
    {
        HideMapLooks(boss);
        if (!BossList.IsModBoss(boss) || LooksOf(boss) is not { } looks) return false;
        MapContext.Boss = boss;
        MapContext.Map = map;
        MapContext.Effects = effects;
        MapContext.TrackSuffix = trackSuffix;
        HookTrace.Count(BossList.Name(boss), nameof(IBossPresentation.ShowMapLook));
        try
        {
            return looks.ShowMapLook(MapContext);
        }
        catch (Exception e)
        {
            Tell(BossList.Name(boss), nameof(IBossPresentation.ShowMapLook), e);
            return false;
        }
        finally
        {
            MapContext.Map = null!;
            MapContext.Effects = [];
        }
    }

    /// <summary>Takes the map looks of the mod bosses away, all but <paramref name="except"/>'s (the boss whose look is coming)</summary>
    internal static void HideMapLooks(BossType? except = null)
    {
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || boss == except || LooksOf(boss) is not { } looks) continue;
            Hide(BossList.Name(boss), looks);
        }
    }

    private static void Hide(string name, IBossPresentation looks)
    {
        try
        {
            looks.HideMapLook();
        }
        catch (Exception e)
        {
            Tell(name, nameof(IBossPresentation.HideMapLook), e);
        }
    }

    /// <summary>
    /// Back at the main menu: the match's map is gone, and with it every look on it, so the bosses are told to put theirs
    /// away (#419). A look that waited for that keeps no frames after its match.
    /// </summary>
    internal static void LeaveMatch() => HideMapLooks();

    /// <summary>The defeat or victory screen opened with this boss on it</summary>
    internal static void Screen(BossType boss, bool elite, bool victory, GameObject screen, Image? icon)
    {
        if (!BossList.IsModBoss(boss) || LooksOf(boss) is not { } looks) return;
        ScreenContext.Boss = boss;
        ScreenContext.Elite = elite;
        ScreenContext.Screen = screen;
        ScreenContext.Icon = icon;
        var hook = victory ? nameof(IBossPresentation.OnVictoryScreen) : nameof(IBossPresentation.OnDefeatScreen);
        HookTrace.Count(BossList.Name(boss), hook);
        try
        {
            if (victory) looks.OnVictoryScreen(ScreenContext);
            else looks.OnDefeatScreen(ScreenContext);
        }
        catch (Exception e)
        {
            Tell(BossList.Name(boss), hook, e);
        }
        finally
        {
            ScreenContext.Screen = null!;
            ScreenContext.Icon = null;
        }
    }

    private static void Tell(string boss, string hook, Exception e)
    {
        HookTrace.Failed(boss, hook, e);
        if (Told.Add($"{boss}/{hook}")) ModHelper.Warning<CustomBossChallenge>($"The boss {boss} failed in {hook}: {e}");
    }

    /// <summary>Tests only: the failures logged so far, as boss/hook</summary>
    internal static IReadOnlyCollection<string> ToldKeys => Told;

    /// <summary>Tests only: forget which failures were already logged</summary>
    internal static void ForgetTold() => Told.Clear();
}
