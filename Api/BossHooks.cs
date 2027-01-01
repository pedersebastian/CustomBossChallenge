using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>
/// Calls the hooks of the mod bosses a match has in it (#370). The patches of the game's boss manager call here, once for
/// all bosses, instead of one patch for each boss. A match without a mod boss has an empty list, so every call returns at
/// once. Every call into a boss is guarded: an exception is logged once for the boss and the hook, and neither stops the
/// match nor the other bosses.
/// </summary>
internal static class BossHooks
{
    /// <summary>The mutator the game dresses the bloons a boss sends in with</summary>
    public static string BossSkinMutator => CbcApi.BossSkinMutator;

    private sealed class Entry(BossType id, string name, IBossHooks hooks)
    {
        public readonly BossType Id = id;
        public readonly string Name = name;
        public readonly IBossHooks Hooks = hooks;
        public readonly string TickKey = "Boss " + name;
        public readonly HashSet<string> Owned = new(hooks.OwnedBloonIds ?? Array.Empty<string>());
        public float LastHealth = -1;
        /// <summary>The frame this boss was last on the map, counted from 1, or 0 when it hasn't been</summary>
        public long LastOnMap;
        /// <summary>The round its last tier came in, or 0</summary>
        public int ArrivedInRound;
        public readonly HookFailures TickFailures = new();
        public readonly BossMatchContext Match = new() {Boss = id};
        public readonly BossTickContext Tick = new() {Boss = id};
        public readonly BossTierContext Tier = new() {Boss = id};
        public readonly BossSkullContext Skull = new() {Boss = id};
        /// <summary>The model id the thresholds in <see cref="SkullShares"/> are of, so they are read once per tier</summary>
        public string? SkullModelId;
        public float[]? SkullShares;
        /// <summary>The skulls told for the tier on the map, so one is told once also after the boss heals back over it (#478)</summary>
        public readonly SkullsTold SkullsTold = new();
        public readonly OwnedBloonContext OwnedLeak = new() {Boss = id};
        public readonly DelayedActions<BossContext> Later = new();
        public readonly BossHitters Hitters = new();
        public readonly Action<Exception> TellLater = e => Tell(name, "what it does After some seconds", e);
        public readonly BossAbilities.Tell TellAbility = (ability, e) => Tell(name, $"the ability {ability}", e);
    }

    /// <summary>What a boss shows on the screen in a match (<see cref="Visuals.BossPanels"/>)</summary>
    internal sealed record Look(BossType Boss, string Name)
    {
        public readonly BossPanel Panel = new();
        public readonly BossShieldBar Shield = new();

        /// <summary>What the boss can do now, for what is asked outside a hook. It has no manager before the first simulation frame.</summary>
        public BossTickContext? Context;
    }

    /// <summary>What the bosses in the match show, in the order of the boss list; empty outside a match</summary>
    internal static Look[] Looks { get; private set; } = [];

    private static Entry[] active = [];

    /// <summary>The seed of the match the bosses are in, which each boss's own is made from (<see cref="CbcApi.SeedFor"/>)</summary>
    private static int matchSeed;

    /// <summary>The boss manager of the match the bosses are in, for the contexts that don't get one with their event</summary>
    private static BossBloonManager? matchManager;
    private static HashSet<string> owned = new();
    private static readonly HashSet<string> Told = new();

    /// <summary>The boss tier on the map as of the last simulation frame, for the per-frame visuals (#402)</summary>
    internal static (BossType Boss, int Tier, bool Elite)? OnMap { get; private set; }

    /// <summary>
    /// Tests only: hooks to call for a boss in place of its own, so a counting stub can play a real boss's game without
    /// a boss of its own on the list. Put back to null afterwards.
    /// </summary>
    internal static Func<BossType, IBossHooks?>? Override { get; set; }

    private static readonly Dictionary<BossType, Action<BossTickContext>> NextTick = new();

    /// <summary>What the boss's SaveState gives now, or null; for the developer console, which changes nothing with it</summary>
    internal static string? StateOf(BossType boss) =>
        Array.Find(active, entry => entry.Id == boss) is { } entry && SaveStates()?.TryGetValue(entry.Name, out var state) == true ? state : null;

    /// <summary>Tests only: what the boss was given back at the start of the match it is in</summary>
    internal static string? ResumedStateOf(BossType boss) => Array.Find(active, entry => entry.Id == boss)?.Match.ResumedState;

    /// <summary>Tests only: runs something once, right after the boss's next OnTick, with its context</summary>
    internal static void RunNextTick(BossType boss, Action<BossTickContext> act) => NextTick[boss] = act;

    internal static bool WaitsForTick(BossType boss) => NextTick.ContainsKey(boss);

    internal static void ForgetNextTicks() => NextTick.Clear();

    /// <summary>The bosses with hooks in the match now</summary>
    internal static IReadOnlyList<BossType> ActiveBosses => active.Select(entry => entry.Id).ToArray();

    /// <summary>Whether any boss in the match owns bloons: the leak and skin patches look no further when not</summary>
    internal static bool HasOwned => owned.Count > 0;

    internal static bool IsOwned(string? id) => id != null && owned.Contains(id);

    /// <summary>Whether the boss lists the bloon as its own; several bosses of a match may list the same one</summary>
    internal static bool IsOwnedBy(BossType boss, string id) => Array.Exists(active, entry => entry.Id == boss && entry.Owned.Contains(id));

    private static IBossHooks? HooksOf(BossType boss) =>
        Override?.Invoke(boss) ?? BossApi.Default.Find(boss) as IBossHooks;

    /// <summary>The model the bosses changed last; kept, so a new model can't be made at its address</summary>
    private static GameModel? changed;

    /// <summary>
    /// The game has made a match's model and CBC has made its changes to it (#401): the bosses the setup uses change it,
    /// in the order of the boss list, and never the same model twice
    /// </summary>
    internal static void ChangeMatchModel(GameModel model, BossOptions options)
    {
        if (changed?.Pointer == model.Pointer) return;
        changed = model;
        // A match still going is over before the new one's model is changed, so a boss that sets something up here
        // and puts it away in OnMatchEnd keeps it (#423)
        if (active.Length > 0) EndMatch();

        var setup = new BossSetup(options, InGameData.CurrentGame?.selectedMode);
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || !options.Uses(boss) || HooksOf(boss) is not { } hooks) continue;
            try
            {
                HookTrace.Count(BossList.Name(boss), nameof(IBossHooks.ChangeMatchModel));
                hooks.ChangeMatchModel(new BossModelContext {Boss = boss, GameModel = model, Setup = setup});
            }
            catch (Exception e)
            {
                Tell(BossList.Name(boss), nameof(IBossHooks.ChangeMatchModel), e);
            }
        }
    }

    /// <summary>
    /// CBC has made the model of an extra tier (6 to 10) of a mod boss (#467): the boss changes it. A boss that throws leaves
    /// the tier as CBC made it, and is told about once.
    /// </summary>
    internal static void ChangeExtraTier(BossType boss, bool elite, int tier, BloonModel model, BloonModel tier5)
    {
        if (!BossList.IsModBoss(boss) || HooksOf(boss) is not { } hooks) return;

        try
        {
            HookTrace.Count(BossList.Name(boss), nameof(IBossHooks.ChangeExtraTier), tier);
            hooks.ChangeExtraTier(new BossExtraTierContext {Boss = boss, Elite = elite, Tier = tier, Model = model, Tier5 = tier5});
        }
        catch (Exception e)
        {
            Tell(BossList.Name(boss), nameof(IBossHooks.ChangeExtraTier), e);
        }
    }

    /// <summary>
    /// A match starts or restarts (the boss manager's Init, which a restart reaches too): the last match's bosses are told it
    /// is over, whatever the new match is, and the bosses of the new one are found and told it begins
    /// </summary>
    internal static void BeginMatch(BossBloonManager? manager)
    {
        EndMatch(manager);

        if (!CustomBossState.IsActive || CustomBossState.ActiveOptions is not { } options)
        {
            return;
        }

        // The bosses' per-frame visuals (#372) follow the same bosses
        BossLooks.BeginMatch(options);
        HookTrace.NewMatch();

        var found = new List<Entry>();
        foreach (var boss in BossList.All)
        {
            if (!BossList.IsModBoss(boss) || !options.Uses(boss) || HooksOf(boss) is not { } hooks) continue;
            try
            {
                found.Add(new Entry(boss, BossList.Name(boss), hooks));
            }
            catch (Exception e)
            {
                Tell(BossList.Name(boss), "OwnedBloonIds", e);
            }
        }

        active = found.ToArray();
        Looks = found.Select(entry => new Look(entry.Id, entry.Name)).ToArray();
        matchManager = manager;
        owned = new HashSet<string>(active.SelectMany(entry => entry.Owned));
        foreach (var (key, message) in BossRegistry.Default.OwnedIdProblems(
                     active.Select(entry => (entry.Name, (IReadOnlyCollection<string>) entry.Owned)).ToArray()))
        {
            if (Told.Add(key)) ModHelper.Warning<CustomBossChallenge>(message);
        }

        // A retry and a continued game get the seed the round was saved with; any other match a new one
        matchSeed = CbcApi.ParseSeed(CustomBossState.ResumedBossState(CbcApi.SeedKey)) ?? CbcApi.NewSeed();
        var setup = new BossSetup(options, InGameData.CurrentGame?.selectedMode);
        foreach (var (entry, look) in active.Zip(Looks))
        {
            entry.Match.Look = entry.Tick.Look = entry.Tier.Look = entry.Skull.Look = entry.OwnedLeak.Look = look;
            look.Context = entry.Tick;
            entry.Match.Later = entry.Tick.Later = entry.Tier.Later = entry.Skull.Later = entry.OwnedLeak.Later = entry.Later;
            entry.Match.Hitters = entry.Tick.Hitters = entry.Tier.Hitters = entry.Skull.Hitters = entry.OwnedLeak.Hitters = entry.Hitters;
            entry.Match.Manager = manager;
            entry.Match.Setup = setup;
            entry.Tick.Setup = entry.Tier.Setup = entry.Skull.Setup = entry.OwnedLeak.Setup = setup;
            entry.Match.ResumedState = CustomBossState.ResumedBossState(entry.Name);
            entry.Match.Seed = entry.Tick.Seed = entry.Tier.Seed = entry.Skull.Seed = entry.OwnedLeak.Seed = CbcApi.SeedFor(matchSeed, entry.Name);
            Call(entry, nameof(IBossHooks.OnMatchStart), () => entry.Hooks.OnMatchStart(entry.Match));
        }
    }

    /// <summary>The match is over: the bosses in it are told, and the list is empty until the next match</summary>
    internal static void EndMatch(BossBloonManager? manager = null)
    {
        BossLooks.EndMatch();
        BossTowerEffects.ReleaseAll();
        BossTowerSlows.Clear();
        BossBody.Clear();
        BloonSpeeds.Clear();
        OwnedBloons.Clear();
        Visuals.BossMapRings.Clear();
        Visuals.TowerMarks.Clear();
        Visuals.ScreenGlow.Clear();
        Visuals.BodyModels.Clear();
        Visuals.BossMusic.Clear();
        Visuals.Announcer.Clear();
        var ending = active;
        active = [];
        Looks = [];
        matchManager = null;
        owned = new HashSet<string>();
        OnMap = null;
        foreach (var entry in ending)
        {
            entry.Match.Manager ??= manager;
            entry.Match.OwnBoss = null;
            entry.Match.Tier = 0;
            entry.Match.Elite = false;
            Call(entry, nameof(IBossHooks.OnMatchEnd), () => entry.Hooks.OnMatchEnd(entry.Match));
        }
    }

    /// <summary>
    /// What the bosses in the match want saved with the round, by boss name, or null when none of them does. A boss that
    /// fails or gives too much is left out; the round is saved all the same.
    /// </summary>
    internal static Dictionary<string, string>? SaveStates()
    {
        Dictionary<string, string>? states = null;
        foreach (var entry in active)
        {
            string? state = null;
            SetOnMap(entry, entry.Match, matchManager);
            Call(entry, nameof(IBossHooks.SaveState), () => state = entry.Hooks.SaveState(entry.Match));
            if (HookTrace.Detailed) HookTrace.NoteSaved(entry.Name, state);
            if (state == null) continue;
            if (state.Length > CbcApi.MaxBossStateLength)
            {
                if (Told.Add($"{entry.Name}/{nameof(IBossHooks.SaveState)}"))
                {
                    ModHelper.Warning<CustomBossChallenge>(
                        $"The boss {entry.Name} gave {state.Length} characters to save, more than {CbcApi.MaxBossStateLength}: not saved");
                }
                continue;
            }
            (states ??= new Dictionary<string, string>())[entry.Name] = state;
        }

        return states;
    }

    /// <summary>
    /// What is saved with a round: the bosses' states (<see cref="SaveStates"/>) and the match's seed, so a retry and a
    /// continued game draw the same as the match did. Null when no mod boss is in the match.
    /// </summary>
    internal static Dictionary<string, string>? SnapshotStates()
    {
        if (active.Length == 0) return SaveStates();
        var states = SaveStates() ?? new Dictionary<string, string>();
        states[CbcApi.SeedKey] = matchSeed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return states;
    }

    /// <summary>One simulation frame: every boss in the match gets it, the one on the map or not</summary>
    internal static void Tick(BossBloonManager manager)
    {
        var bosses = active;
        if (bosses.Length == 0 || manager.sim == null) return;

        matchManager = manager;
        var current = manager.CurrentBoss;
        var parsed = current?.bloonModel?.id is { } id ? BossRegistry.Default.ParseModelId(id) : null;
        var currentOwner = parsed?.Boss.Id;
        OnMap = parsed is { } there ? (there.Boss.Id, manager.CurrentBossTier, there.Elite) : null;
        var frame = (long) manager.sim.time.elapsed;
        // One of these that fails doesn't take the others, or the bosses' own hooks, with it
        Contained.Run("effects on towers", frame, BossTowerEffects.Expire);
        Contained.Run("slowed towers", frame, BossTowerSlows.Expire);
        Contained.Run("boss's body", (current, frame), static step => BossBody.Step(step.current, step.frame));
        Contained.Run("bloon speeds", frame, BloonSpeeds.Step);
        Contained.Run("rings on the map", (current, frame), static step => Visuals.BossMapRings.Step(step.current, step.frame));
        Contained.Run("marks on towers", (current, frame), static step => Visuals.TowerMarks.Step(step.current, step.frame));
        Contained.Run("glow of the screen", (current, frame), static step => Visuals.ScreenGlow.Step(step.current, step.frame));
        Contained.Run("boss's music", OnMap, Visuals.BossMusic.Step);
        Contained.Run("boss's own bloons", 0, static _ => OwnedBloons.Step(OwnedPopped));
        var chimps = InGameData.CurrentGame?.selectedMode == BossOptions.ChimpsMode;
        foreach (var entry in bosses)
        {
            var own = currentOwner == entry.Id ? current : null;
            var context = entry.Tick;
            context.Manager = manager;
            context.Frame = frame;
            context.CurrentBoss = current;
            context.OwnBoss = own;
            context.Tier = own != null ? manager.CurrentBossTier : 0;
            context.Elite = own != null && parsed!.Value.Elite;
            if (own != null) entry.LastOnMap = frame + 1;
            context.HealthLastFrame = entry.LastHealth;
            if (own != null) context.Hits.Record(frame, context.HealthLost);
            else context.Hits.Clear();
            context.HighestDefeatedTier = CustomBossState.HighestDefeatedTier;
            context.IsChimps = chimps;

            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            Contained.Run("damage by class", (entry, own, frame), static step => step.entry.Hitters.Step(step.own, step.frame));
            if (own != null && entry.Hooks.IgnoresSkullSkips)
            {
                Contained.Run("skipped skulls", (manager, own), static step => Patches.HealthPercentTrigger_Trigger.Step(step.manager, step.own));
            }
            if (own != null && entry.LastHealth >= 0)
            {
                Contained.Run("skulls", (entry, manager, own, parsed!.Value.Elite),
                    static step => CallSkulls(step.entry, step.manager, step.own, step.Elite));
            }
            CallEachFrame(entry, nameof(IBossHooks.OnTick), entry.TickFailures, () => entry.Hooks.OnTick(context));
            Contained.Run("abilities", (entry, context), static step => step.entry.Match.Abilities.Tick(step.context, step.entry.TellAbility));
            Contained.Run("boss's later actions", (entry, context, frame, boss: context.IsAlive ? own!.Pointer : IntPtr.Zero),
                static step => step.entry.Later.Run(step.frame, step.boss, step.context, step.entry.TellLater));
            if (NextTick.Count > 0 && NextTick.Remove(entry.Id, out var act)) Contained.Run("boss's next action", context, act);
            CustomBossChallenge.UpdateTicks[entry.TickKey] = (CustomBossChallenge.UpdateTicks.TryGetValue(entry.TickKey, out var ticks) ? ticks : 0) +
                                                             System.Diagnostics.Stopwatch.GetTimestamp() - start;
            entry.LastHealth = own != null ? (float) own.health : -1;
            if (HookTrace.Detailed && frame > 0 && frame % BossTimer.Frames(HookTrace.ReportEverySeconds) == 0)
            {
                if (HookTrace.Report(entry.Name, context.Tier) is { } line) ModHelper.Msg<CustomBossChallenge>(line);
            }
        }
    }

    /// <summary>
    /// The skulls <paramref name="own"/> went past since the last frame are told to its boss (#440). Found from the health
    /// share, not from a patch on damage.
    /// </summary>
    private static void CallSkulls(Entry entry, BossBloonManager manager, Bloon own, bool elite)
    {
        var model = own.bloonModel;
        var max = model?.maxHealth ?? 0;
        if (model == null || max <= 0) return;

        if (entry.SkullModelId != model.id)
        {
            entry.SkullModelId = model.id;
            entry.SkullShares = ModCustomBoss.SkullsOf(model)?.OrderByDescending(share => share).ToArray();
        }
        var shares = entry.SkullShares;
        if (shares == null || shares.Length == 0) return;

        var crossed = entry.SkullsTold.Fresh(manager.CurrentBossTier, SkullMath.CrossedHealth(shares, max, entry.LastHealth, own.health));
        if (crossed.Count == 0) return;

        var context = entry.Skull;
        context.Manager = manager;
        context.Bloon = own;
        context.Tier = manager.CurrentBossTier;
        context.Elite = elite;
        context.Skulls = shares.Length;
        Visuals.BodyModels.Play(own, Visuals.BodyModels.Skull);
        foreach (var skull in crossed)
        {
            context.Skull = skull;
            context.Threshold = shares[skull - 1];
            Call(entry, nameof(IBossHooks.OnSkull), () => entry.Hooks.OnSkull(context), context.Tier);
            entry.Match.Abilities.AtSkull(context, entry.TellAbility);
        }

        // After all of them, so two skulls of one hit are told the same
        entry.Hitters.PastSkull(context.Frame);
    }

    /// <summary>A boss tier has spawned: the boss it belongs to is told</summary>
    internal static void Spawned(BossBloonManager manager, int tier)
    {
        var spawned = TierEvent(manager, manager.CurrentBoss, tier, nameof(IBossHooks.OnSpawn), (hooks, context) => hooks.OnSpawn(context));
        if (spawned == null) return;
        spawned.ArrivedInRound = BossRounds.Current;
        spawned.Match.Abilities.Arrived(spawned.Tier, spawned.TellAbility);
    }

    /// <summary>A round has begun, and a boss that comes with it is there</summary>
    internal static void RoundStarted(BossBloonManager manager)
    {
        foreach (var entry in active)
        {
            SetOnMap(entry, entry.Match, manager);
            Call(entry, nameof(IBossHooks.OnRoundStart), () => entry.Hooks.OnRoundStart(entry.Match));
            if (entry.ArrivedInRound != BossRounds.Current) entry.Match.Abilities.RoundStarted(entry.Match, entry.TellAbility);
        }
    }

    /// <summary>A mod boss was beaten</summary>
    internal static void Defeated(BossBloonManager? manager, Bloon boss, int tier)
    {
        TierEvent(manager, boss, tier, nameof(IBossHooks.OnTierDefeated), (hooks, context) => hooks.OnTierDefeated(context));
        Visuals.BodyModels.Defeated(boss);
    }

    /// <summary>A mod boss left the map with health left</summary>
    internal static void Leaked(BossBloonManager? manager, Bloon boss, int tier) => TierEvent(manager, boss, tier,
        nameof(IBossHooks.OnLeak), (hooks, context) => hooks.OnLeak(context));

    /// <returns>The boss that was told, or null when it isn't one of the match's mod bosses</returns>
    private static Entry? TierEvent(BossBloonManager? manager, Bloon? boss, int tier, string hook, Action<IBossHooks, BossTierContext> call)
    {
        if (active.Length == 0 || boss?.bloonModel?.id is not { } id || BossRegistry.Default.ParseModelId(id) is not { } parsed) return null;

        foreach (var entry in active)
        {
            if (entry.Id != parsed.Boss.Id) continue;
            var context = entry.Tier;
            context.Manager = manager ?? matchManager;
            context.Bloon = boss;
            context.Tier = tier;
            context.Elite = parsed.Elite;
            Call(entry, hook, () => call(entry.Hooks, context), tier);
            return entry;
        }

        return null;
    }

    /// <summary>
    /// Whether the bloon is a mod boss's own tier, which leaving with health left makes a leak and not a defeat. Only mod
    /// bosses: the game's own are as they were.
    /// </summary>
    internal static bool IsModBossModel(string? id) => BossRegistry.Default.ParseModelId(id) is {Boss.IsMod: true};

    /// <summary>
    /// An owned bloon leaked: the boss that owns it is asked. When several list its id, only the one on the map is, or the
    /// last of them that was, and the first of the boss list before any of them has been (#402).
    /// </summary>
    /// <returns>Whether the boss dealt with it, so the player loses no lives for it</returns>
    internal static bool OwnedLeaked(Bloon bloon)
    {
        var id = bloon.bloonModel?.id;
        if (id == null || !owned.Contains(id)) return false;

        if (OwnerOf(id) is not { } owner) return false;

        var handled = false;
        Contained.Run("boss's own bloons", () =>
        {
            // The game takes it off the map right after, which is not a pop
            OwnedBloons.Leaked(bloon);
            SetOnMap(owner, owner.OwnedLeak, matchManager);
            owner.OwnedLeak.Bloon = bloon;
            owner.OwnedLeak.Id = id;
            owner.OwnedLeak.Position = OwnedBloons.PlaceOf(bloon);
            Call(owner, nameof(IBossHooks.OnOwnedBloonLeaked), () => handled = owner.Hooks.OnOwnedBloonLeaked(owner.OwnedLeak));
        });
        return handled;
    }

    /// <summary>A bloon that a boss owns was popped: its boss is told</summary>
    private static void OwnedPopped(Bloon bloon, string id, UnityEngine.Vector2 at)
    {
        if (OwnerOf(id) is not { } owner) return;
        SetOnMap(owner, owner.OwnedLeak, matchManager);
        owner.OwnedLeak.Bloon = bloon;
        owner.OwnedLeak.Id = id;
        owner.OwnedLeak.Position = at;
        Call(owner, nameof(IBossHooks.OnOwnedBloonPopped), () => owner.Hooks.OnOwnedBloonPopped(owner.OwnedLeak));
    }

    /// <summary>
    /// The boss an owned bloon is for: when several list its id the one on the map, or the last of them that was, and the
    /// first of the boss list before any of them has been (#402). MaxBy gives the first of equals.
    /// </summary>
    private static Entry? OwnerOf(string id) => active.Where(entry => entry.Owned.Contains(id)).MaxBy(entry => entry.LastOnMap);

    /// <summary>For a hook that isn't about a tier: the context gets this boss's tier on the map, or none</summary>
    private static void SetOnMap(Entry entry, BossContext context, BossBloonManager? manager)
    {
        context.Manager = manager;
        var current = manager?.CurrentBoss;
        var parsed = current?.bloonModel?.id is { } id ? BossRegistry.Default.ParseModelId(id) : null;
        var own = parsed?.Boss.Id == entry.Id;
        context.OwnBoss = own ? current : null;
        context.Tier = own ? manager!.CurrentBossTier : 0;
        context.Elite = own && parsed!.Value.Elite;
    }

    private static bool Call(Entry entry, string hook, Action call, int tier = 0)
    {
        HookTrace.Count(entry.Name, hook, tier);
        var timed = HookTrace.Detailed;
        var start = timed ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        try
        {
            call();
            return true;
        }
        catch (Exception e)
        {
            Tell(entry.Name, hook, e);
            return false;
        }
        finally
        {
            if (timed) HookTrace.Time(entry.Name, hook, System.Diagnostics.Stopwatch.GetTimestamp() - start);
        }
    }

    /// <summary>A hook called every frame: one that keeps failing is left alone for the rest of the match (#402)</summary>
    private static void CallEachFrame(Entry entry, string hook, HookFailures failures, Action call)
    {
        if (failures.Stopped) return;
        if (Call(entry, hook, call)) failures.Succeeded();
        else if (failures.Failed()) TellStopped(entry.Name, hook);
    }

    private static void TellStopped(string boss, string hook)
    {
        Told.Add($"{boss}/{hook}/stopped");
        ModHelper.Warning<CustomBossChallenge>(
            $"The boss {boss} failed in {hook} {HookFailures.Limit} frames in a row: not called again in this match");
    }

    /// <summary>Whether the bloon is a tier of a boss in the match that does everything at every skull</summary>
    internal static bool IgnoresSkullSkips(Bloon? bloon) => HooksOf(bloon?.bloonModel)?.IgnoresSkullSkips == true;

    /// <summary>Whether the model is a tier of a boss in the match that nothing slows</summary>
    internal static bool IgnoresSlows(BloonModel? model) => HooksOf(model)?.IgnoresSlows == true;

    private static IBossHooks? HooksOf(BloonModel? model) =>
        active.Length > 0 && model?.id is { } id && BossRegistry.Default.ParseModelId(id) is { } parsed
            ? Array.Find(active, entry => entry.Id == parsed.Boss.Id)?.Hooks
            : null;

    /// <summary>A part of a boss's hook: what it fails at is told once and goes no further</summary>
    internal static bool Guard(string boss, string part, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            Tell(boss, part, e);
            return false;
        }
    }

    private static void Tell(string boss, string hook, Exception e)
    {
        HookTrace.Failed(boss, hook, e);
        if (Told.Add($"{boss}/{hook}")) ModHelper.Warning<CustomBossChallenge>($"The boss {boss} failed in {hook}: {e}");
    }

    /// <summary>Tests only: the failures logged so far, as boss/hook</summary>
    internal static IReadOnlyCollection<string> ToldKeys => Told;

    /// <summary>Tests only: forget which failures were already logged, so a test sees the first one</summary>
    internal static void ForgetTold() => Told.Clear();
}
