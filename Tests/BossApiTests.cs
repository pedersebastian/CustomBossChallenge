using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Base of the tests of the boss API (#363): they run against the test boss (#369), a mod of its own that adds one boss
/// from outside this DLL. Its DLL has to be in Mods and loaded with this one:
/// <c>--modhelper.only=CustomBossChallenge;CustomBossChallenge.TestBoss;</c> (Run-InGameTests.ps1 does both). The boss
/// says it is available only while <see cref="SwitchVariable"/> is 1, which the test sets itself and clears after.
/// </summary>
public abstract class BossApiTest : CustomBossTest
{
    protected const string TestBossName = "TestBoss";
    public const string SwitchVariable = "CBC_TESTBOSS";

    /// <summary>The boss the test mod added, with a message that says what to do when it isn't there</summary>
    protected static BossType TestBoss
    {
        get
        {
            if (!BossList.TryParse(TestBossName, out var boss))
            {
                throw new InvalidOperationException("The test boss is not registered. Build TestBoss/CustomBossChallenge.TestBoss.csproj " +
                    "and start the game with --modhelper.only=CustomBossChallenge;CustomBossChallenge.TestBoss;");
            }

            return boss;
        }
    }

    protected sealed override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(SwitchVariable);
        System.Environment.SetEnvironmentVariable(SwitchVariable, "1");
        try
        {
            _ = TestBoss;
            yield return RunOn();
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(SwitchVariable, before);
        }
    }

    protected abstract IEnumerator RunOn();
}

/// <summary>
/// The test boss is found by name, plays as its host, is only offered while it says it is available, and gets models with
/// the health and speed of its tables
/// </summary>
public class BossApiRegistryTest : BossApiTest
{
    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        Assert(BossList.IsModBoss(boss), "A boss from another mod is a mod boss");
        Assert(!Enum.IsDefined(boss), "Its value is not one the game uses");
        AssertEquals(BossList.Name(boss), TestBossName, "Its name");
        AssertEquals(BossList.Host(boss), BossType.Bloonarius, "It plays as its host");
        var definition = BossApi.DefinitionOf(boss);
        AssertNotNull(definition, "The definition is kept");
        AssertEquals(definition!.Boss, boss, "The definition knows its value");

        Assert(BossList.IsAvailable(boss), "Available while the tests switch it on");
        Assert(BossList.Available.Contains(boss), "Listed for the Boss Creator");
        Assert(TierBossMath.Bosses.Contains(TestBossName), "Offered per tier");
        System.Environment.SetEnvironmentVariable(SwitchVariable, null);
        Assert(!BossList.IsAvailable(boss), "Not available without the switch");
        Assert(!BossList.Available.Contains(boss), "Not listed without the switch");
        Assert(BossList.IsKnown(boss), "Still known, so a setup with it is kept");
        System.Environment.SetEnvironmentVariable(SwitchVariable, "1");

        // Models: added once, from the host's, with the tables' numbers
        var game = Game.instance.model;
        BossApi.AddModels(game);
        AssertEquals(BossApi.AddModels(game), 0, "Adding again adds nothing");
        foreach (var elite in new[] {false, true})
        {
            for (var tier = 1; tier <= CbcApi.Tiers; tier++)
            {
                var id = BossOptions.BossIdOf(boss, elite, tier);
                AssertEquals(id, $"{TestBossName}{(elite ? "Elite" : "")}{tier}", "Model id");
                var model = game.GetBloon(id);
                AssertEquals(model.maxHealth, (elite ? definition.EliteTierHealth : definition.TierHealth)[tier - 1], $"{id} health");
                Assert(Approximately(model.speed, (elite ? definition.EliteTierSpeed : definition.TierSpeed)[tier - 1]), $"{id} speed {model.speed}");
                var host = game.GetBloon(BossOptions.BossIdOf(BossType.Bloonarius, elite, tier));
                Assert(model.maxHealth != host.maxHealth, $"{id} has its own health, not the host's");
                AssertEquals(model.behaviors.Length, host.behaviors.Length, $"{id} has the host's behaviours");
            }
        }

        AssertEquals(BossList.Name(BossType.Bloonarius), "Bloonarius", "The game's bosses are as they were");
        AssertEquals(BossApi.DefinitionOf(BossType.Bloonarius), null, "The game's bosses have no definition");
        yield break;
    }
}

/// <summary>
/// The rounds a boss mod brings (#371), without playing a match: a boss with no rounds of its own plays its host's, one
/// with rounds has a set called by its name that goes into the match's rounds as CBC's own sets do, and Apopalypse's
/// random rounds stay as they are. The rounds are given by a stand-in definition for the test boss, which has none.
/// </summary>
public class BossApiRoundsTest : BossApiTest
{
    private const string Json = "{\"rounds\":[{\"roundNumber\":1,\"addToRound\":false,\"bloonGroups\":" +
                                "[{\"bloon\":\"Blue\",\"count\":7,\"start\":0,\"duration\":3}]}]}";

    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        var name = TestBossName.ToLowerInvariant();

        // No rounds of its own: the host's set, and nothing of the boss's own is a round set
        AssertEquals(BossOptions.BossEventRoundSet(boss), "bloonarius", "A boss without rounds plays its host's");
        Assert(!BossOptions.IsModRoundSet(name), "It has no round set of its own");

        var own = new StubBoss {BossName = TestBossName, RoundSetJson = Json};
        BossApi.Default.DefinitionOverride = asked => asked == boss ? own : null;
        try
        {
            AssertEquals(BossOptions.BossEventRoundSet(boss), name, "A boss with rounds plays its own");
            Assert(BossOptions.IsModRoundSet(name), "Its set is one of the mod's");
            AssertEquals(BossOptions.EventRoundSet(boss, BossOptions.ChimpsMode), "chimpsboss", "CHIMPS has its own rounds");
            AssertEquals(BossOptions.EventRoundSet(boss, BossOptions.ChimpsMode, ChimpsRounds.Own), name, "Own rounds in CHIMPS when asked");
            var options = new BossOptions {Boss = boss, BossEventRounds = true};
            Assert(!options.UsesBossEventRoundsIn(BossOptions.ApopalypseMode), "Apopalypse keeps its random rounds");

            var read = ChimpsRoundSet.Rounds(name);
            AssertEquals(read.Count, 1, "The boss's rounds are read");
            AssertEquals(read[0].Groups[0].Bloon, "Blue", "Its bloon");

            var normal = GameData.Instance.RoundSetByName("DefaultRoundSet").rounds;
            var rounds = BossEventRounds.ChimpsRounds(normal, name);
            AssertEquals(rounds.Length, normal.Length, "The match keeps its length");
            AssertEquals(rounds[0].groups.Length, 1, "Round 1 is the boss's");
            AssertEquals(rounds[0].groups[0].bloon, "Blue", "With the boss's bloon");
            AssertEquals(rounds[0].groups[0].count, 7, "And its count");
            Assert(rounds[1] == normal[1], "Round 2 is the game's own");

            // What the boss gives is asked again, not kept from the first time
            own.RoundSetJson = Json.Replace("\"Blue\"", "\"Green\"");
            AssertEquals(ChimpsRoundSet.Rounds(name)[0].Groups[0].Bloon, "Green", "Changed rounds are read again");
        }
        finally
        {
            BossApi.Default.DefinitionOverride = null;
        }

        AssertEquals(BossOptions.BossEventRoundSet(boss), "bloonarius", "Back to the host's rounds");
        yield break;
    }
}

/// <summary>
/// How a boss shows itself (#372), without a match: no portrait or icon means the host's, a boss's own is used, one that
/// throws means the host's and is logged once; the frames of the bosses in a match go to each boss on its own, and a
/// boss that is busy keeps getting frames after the match; a boss without a map look leaves the host's effects.
/// </summary>
public class BossApiLooksTest : BossApiTest
{
    protected override bool ExpectsHookFailures => true;

    private sealed class Looks : IBossPresentation
    {
        public string? Portrait;
        public string? Icon;
        public bool Throw;
        public int Frames;
        public int BusyFrames;
        public int OutOfMatch;
        public int Hidden;
        public int Screens;

        public string? PortraitSprite(bool elite) => Throw ? throw new InvalidOperationException("no portrait") : Portrait;
        public string? HudIconSprite(bool elite) => Icon == null || !elite ? Icon : Icon + "-elite";
        public void HideMapLook() => Hidden++;

        public bool OnUpdate(BossFrameContext context)
        {
            Frames++;
            if (!context.InMatch) OutOfMatch++;
            if (Throw) throw new InvalidOperationException("no frame");
            return BusyFrames-- > 0;
        }

        public void OnDefeatScreen(BossScreenContext context) => Screens++;
    }

    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        BossLooks.ForgetTold();
        var looks = new Looks();
        BossLooks.Override = asked => asked == boss ? looks : null;
        try
        {
            // Nothing given: the host's
            AssertEquals(Menus.BossEditorSection.Portrait(boss, false), Menus.BossEditorSection.Portrait(BossType.Bloonarius, false), "The host's portrait");
            AssertEquals(Menus.BossEditorSection.Portrait(boss, true), Menus.BossEditorSection.Portrait(BossType.Bloonarius, true), "The host's Elite portrait");
            AssertEquals(Visuals.BossHud.HudIcon(boss), Visuals.BossHud.HudIcon(BossType.Bloonarius), "The host's icon");
            AssertEquals(Visuals.BossHud.HudIcon(boss, true), Visuals.BossHud.HudIcon(BossType.Bloonarius), "The host's icon for the Elite too");

            // Its own
            looks.Portrait = "own-portrait";
            looks.Icon = "own-icon";
            AssertEquals(Menus.BossEditorSection.Portrait(boss, false), "own-portrait", "Its portrait");
            AssertEquals(Visuals.BossHud.HudIcon(boss), "own-icon", "Its icon");
            AssertEquals(Visuals.BossHud.HudIcon(boss, true), "own-icon-elite", "Its Elite's icon");

            // One that throws gives the host's, and is logged once
            looks.Throw = true;
            AssertEquals(Menus.BossEditorSection.Portrait(boss, false), Menus.BossEditorSection.Portrait(BossType.Bloonarius, false), "The host's after a throw");
            Menus.BossEditorSection.Portrait(boss, false);
            AssertEquals(BossLooks.ToldKeys.Count(key => key.EndsWith("PortraitSprite")), 1, "Logged once");

            // The frames of a match: a game boss's setup has none to give, the test boss's has
            BossLooks.BeginMatch(new BossOptions {Boss = BossType.Lych});
            AssertEquals(BossLooks.InMatchCount, 0, "A game boss's match has no mod boss");
            BossLooks.BeginMatch(new BossOptions {Boss = boss});
            AssertEquals(BossLooks.InMatchCount, 1, "The test boss is in its match");
            BossLooks.Update();
            AssertEquals(looks.Frames, 1, "It gets a frame");
            Assert(BossLooks.ToldKeys.Any(key => key.EndsWith("OnUpdate")), "A frame that throws is logged");
            BossLooks.Update();
            AssertEquals(BossLooks.ToldKeys.Count(key => key.EndsWith("OnUpdate")), 1, "Once");

            // After the match it keeps getting frames while it is busy, and then no more
            looks.Throw = false;
            looks.BusyFrames = 2;
            BossLooks.EndMatch();
            AssertEquals(BossLooks.LingeringCount, 1, "It lingers");
            var before = looks.Frames;
            for (var i = 0; i < 6; i++) BossLooks.Update();
            AssertEquals(looks.Frames - before, 3, "Frames while busy, then one that says it is done");
            AssertEquals(looks.OutOfMatch, 3, "They say the match is over");
            AssertEquals(BossLooks.LingeringCount, 0, "Then it is let go");

            // One that never says it is done is let go after a while, and its look is taken away (#419)
            var limit = BossLooks.LingerLimit;
            try
            {
                BossLooks.BeginMatch(new BossOptions {Boss = boss});
                looks.BusyFrames = int.MaxValue;
                BossLooks.EndMatch();
                looks.Hidden = 0;
                BossLooks.Update();
                AssertEquals(BossLooks.LingeringCount, 1, "A busy boss lingers");
                BossLooks.LingerLimit = TimeSpan.Zero;
                BossLooks.Update();
                AssertEquals(BossLooks.LingeringCount, 0, "Not past the limit");
                AssertEquals(looks.Hidden, 1, "Its look is taken away then");
            }
            finally
            {
                BossLooks.LingerLimit = limit;
                looks.BusyFrames = 0;
            }

            // Back at the main menu every boss is told to take its look away
            looks.Hidden = 0;
            BossLooks.LeaveMatch();
            AssertEquals(looks.Hidden, 1, "Its look is taken away at the main menu");

            // The map: a boss without a look gives the host's effects, and the others' looks are put away first
            looks.Hidden = 0;
            Assert(!BossLooks.ShowMapLook(BossType.Lych, null!, [], "Track"), "A game boss has no mod look");
            AssertEquals(looks.Hidden, 1, "Every other mod boss's look is taken away");
            BossLooks.HideMapLooks(boss);
            AssertEquals(looks.Hidden, 1, "Not the one that is coming");
            Assert(!BossLooks.ShowMapLook(boss, null!, [], "Track"), "No look of its own means the host's effects");
        }
        finally
        {
            BossLooks.Override = null;
            BossLooks.EndMatch();
        }

        yield break;
    }
}

/// <summary>
/// A boss whose mod isn't installed (#373), without a match: the name is kept through a code, the last setup and the saved
/// setups, the setup can't be played and says which boss is missing, and a last setup that can't be played is kept among
/// the saved ones before the Boss Creator starts from the defaults
/// </summary>
public class BossApiMissingTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cbc-missing-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        var (store, saved) = (BossMode.Store, BossMode.Saved);
        try
        {
            BossList.Resolve("Mistbloon", out var missing);
            Assert(BossList.IsMissing(missing), "A name nobody registered is a missing boss");
            var options = new BossOptions {Boss = missing, Elite = true, Tiers = 2, TierBosses = "Mistbloon,LychElite"}.Sanitized();
            var dcm = BaseDcm();

            // Play says which boss is missing
            AssertEquals(Menus.BossEditorSection.PlayProblem(dcm, options), Menus.Texts.T(Menus.Texts.ModBossMissing, "Mistbloon"), "Why it can't be played");
            Assert(Menus.BossEditorSection.ModBossProblem(new BossOptions {Boss = BossType.Lych}, null) == null, "A game boss has no problem");

            // A code keeps the name and reads back to the same code
            var code = SetupCode.Encode(options, dcm);
            Assert(code.StartsWith(SetupCode.Version8Prefix), $"A setup with a mod boss is a CBC8 code: {code[..8]}");
            Assert(SetupCode.TryDecode(code, out var read, out var readDcm, out _) && readDcm != null, "The code reads");
            AssertEquals(BossList.Name(read.Boss), "Mistbloon", "The code keeps the name");
            AssertEquals(read.TierBosses, options.TierBosses, "And the tiers");
            AssertEquals(SetupCode.Encode(read, readDcm!), code, "It reads back to the same code");

            // The last setup and the saved ones too
            BossMode.Store = new LastSetupStore(System.IO.Path.Combine(folder, "LastSetup.json"));
            BossMode.Saved = new SavedSetupsStore(System.IO.Path.Combine(folder, "SavedSetups.json"));
            BossMode.Store.Save(options, dcm);
            Assert(BossMode.Store.TryLoad(out var last, out _), "The last setup loads");
            AssertEquals(BossList.Name(last.Boss), "Mistbloon", "The last setup keeps the name");

            // The Boss Creator starts from the defaults, but the setup isn't lost: it is among the saved ones, once
            Assert(BossMode.KeepUnplayable(last, dcm), "The setup is kept among the saved ones");
            Assert(BossMode.KeepUnplayable(last, dcm), "It is there already");
            AssertEquals(BossMode.Saved.All.Count, 1, "One saved setup");
            Assert(BossMode.Saved.TryLoad(BossMode.Saved.All[0].Name, out var kept, out _, out _), "It loads");
            AssertEquals(BossList.Name(kept.Boss), "Mistbloon", "The saved setup keeps the name");
            Assert(!BossMode.KeepUnplayable(last with {Tiers = 3}, dcm), "Another setup by the same name isn't the same setup");
        }
        finally
        {
            BossMode.Store = store;
            BossMode.Saved = saved;
            try
            {
                System.IO.Directory.Delete(folder, true);
            }
            catch (Exception)
            {
                // A temporary folder
            }
        }

        yield break;
    }
}

/// <summary>
/// A setup with the test boss: read and written by name in codes, files and per-tier lists, kept while the boss is off,
/// and Random never gives a number
/// </summary>
public class BossApiSetupTest : BossApiTest
{
    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        var dcm = BaseDcm();
        var options = new BossOptions {Boss = boss, Elite = true, Tiers = 3, SpawnRounds = "40,41,42"}.Sanitized();
        AssertEquals(options.Boss, boss, "Sanitizing keeps the boss");
        Assert(options.UsesModBoss, "The setup uses a mod boss");

        var code = SetupCode.Encode(options, dcm);
        Assert(code.StartsWith("CBC8:"), $"A mod boss needs the version that can hold one: {code[..Math.Min(8, code.Length)]}");
        Assert(SetupCode.TryDecode(code, out var decoded, out _, out var problem), $"The code reads back: {problem}");
        AssertEquals(decoded.Boss, boss, "The boss of the code");
        AssertEquals(decoded, options, "The whole setup of the code");

        // Per tier, by name: neither a code nor the options hold the boss's number
        var mixed = new BossOptions {Tiers = 3, SpawnRounds = "40,41,42", TierBosses = $"Lych,{TestBossName}Elite,Random"}.Sanitized();
        AssertEquals(mixed.BossOf(2), (boss, true), "The second tier is the test boss");
        AssertEquals(mixed.BossId(2), $"{TestBossName}Elite2", "Its model");
        Assert(!(mixed.TierBosses ?? "").Contains(((int) boss).ToString()), "No number in the list");
        Assert(SetupCode.TryDecode(SetupCode.Encode(mixed, dcm), out var mixedBack, out _, out problem), $"The mixed code reads back: {problem}");
        AssertEquals(mixedBack, mixed, "A boss per tier round-trips");
        var json = Newtonsoft.Json.JsonConvert.SerializeObject(mixed);
        Assert(!json.Contains(((int) boss).ToString()), $"No number in the file: {json}");

        // Random picks among what is available and leaves nothing Random, whichever boss it picks
        for (var seed = 0; seed < 30; seed++)
        {
            var resolved = mixed.ResolveRandom(new System.Random(seed));
            Assert(!resolved.HasRandom, "Random is resolved");
            AssertEquals(resolved.BossOf(2), (boss, true), "A chosen tier stays");
            Assert(BossList.IsKnown(resolved.BossOf(3).Item1), "Random picked a boss that exists");
        }

        // While the boss is off, a setup with it is still read and kept, but can't be played
        System.Environment.SetEnvironmentVariable(SwitchVariable, null);
        Assert(SetupCode.TryDecode(code, out var kept, out _, out problem), $"A code with an off boss is still read: {problem}");
        AssertEquals(kept.Boss, boss, "Kept while the boss is off");
        Assert(!BossList.Available.Contains(boss), "Not offered while off");
        yield break;
    }
}

/// <summary>
/// Random leaves out a boss that refuses the setup it would be drawn into (#405): here the test boss refuses CHIMPS. The
/// tiers picked when a game starts and the Challenge Editor's Random button never give it there, and do elsewhere. A setup
/// no draw can satisfy doesn't start.
/// </summary>
public class BossApiRandomTest : BossApiTest
{
    /// <summary>Enough that a boss with one ticket in 8 is drawn at least once, in all but about 1 run in 10^11</summary>
    private const int Draws = 200;

    protected override IEnumerator RunOn()
    {
        var boss = TestBoss;
        var fussy = new StubBoss
        {
            BossName = TestBossName, OnSetup = setup => setup.IsChimps && setup.Uses(boss) ? "Not in CHIMPS" : null
        };
        var options = new BossOptions {Tiers = 2, TierBosses = "Lych,Random"}.Sanitized();
        BossApi.Default.DefinitionOverride = asked => asked == boss ? fussy : null;
        try
        {
            bool Drawn(string mode) => Enumerable.Range(0, Draws)
                .Any(_ => BossGameLauncher.Resolve(options, mode).BossOf(2).Item1 == boss);
            Assert(!Drawn(BossOptions.ChimpsMode), "Never in CHIMPS");
            Assert(Drawn("Standard"), "But in a mode it takes");

            bool Randomized(string mode) => Enumerable.Range(0, Draws).Any(_ =>
            {
                var dcm = BaseDcm();
                dcm.mode = mode;
                var random = BossRandomizer.Randomize(dcm, [], advanced: true);
                var problem = BossApi.ProblemOf(random, dcm.mode);
                Assert(problem == null, $"A random setup can be played: {problem}");
                return random.Uses(boss);
            });
            Assert(!Randomized(BossOptions.ChimpsMode), "The Random button never gives it in CHIMPS");
            Assert(Randomized("Standard"), "And does in a mode it takes");

            // A boss that refuses what no draw changes: the game isn't started, and its words are why
            fussy.OnSetup = setup => Enumerable.Range(1, setup.Tiers).Any(setup.IsRandom) ? null : "Not once Random has picked";
            var refused = new BossOptions {Boss = boss, Tiers = 2, TierBosses = ",Random"}.Sanitized();
            AssertEquals(BossGameLauncher.Launch(BaseDcm(), refused), "Not once Random has picked", "Why it didn't start");
        }
        finally
        {
            BossApi.Default.DefinitionOverride = null;
        }

        yield break;
    }
}

/// <summary>
/// A boss for the tests of <see cref="BossApi"/>: it implements the interface and not <see cref="ModCustomBoss"/>, so Mod
/// Helper doesn't find it and the real list never gets it. What it says, and whether it throws, is set by each test.
/// </summary>
internal sealed class StubBoss : IBossDefinition
{
    public string BossName { get; set; } = "Stub";
    public BossType Host { get; set; } = BossType.Bloonarius;
    public int ApiVersion { get; set; } = CbcApi.Version;
    public string MinCbcVersion { get; set; } = "";
    public IReadOnlyList<int> TierHealth { get; set; } = [10, 20, 30, 40, 50];
    public IReadOnlyList<int> EliteTierHealth { get; set; } = [10, 20, 30, 40, 50];
    public IReadOnlyList<float> TierSpeed { get; set; } = [1f, 1f, 1f, 1f, 1f];
    public IReadOnlyList<float> EliteTierSpeed { get; set; } = [1f, 1f, 1f, 1f, 1f];
    public IReadOnlyList<int>? ExtraTierHealth { get; set; }
    public IReadOnlyList<int>? EliteExtraTierHealth { get; set; }
    public IReadOnlyList<float>? ExtraTierSpeed { get; set; }
    public IReadOnlyList<float>? EliteExtraTierSpeed { get; set; }
    public bool IsAvailable { get; set; } = true;
    public double DifficultyWeight { get; set; } = 0.9;
    public double SkullWeight { get; set; } = 0.25;
    public int OwnSkulls { get; set; } = 3;
    public int EliteOwnSkulls { get; set; } = 6;
    public string SourceName { get; set; } = "Stub Mod";
    public string? RoundSetJson { get; set; }
    public string? Problem { get; set; }
    public bool ThrowOnSetup { get; set; }
    public Func<BossSetup, string?>? OnSetup { get; set; }
    public int RandomWeight { get; set; } = 1;
    public bool WebsiteHidden { get; set; }
    public string WebsiteColour { get; set; } = "";
    public string WebsiteDisplayName { get; set; } = "";
    public string WebsiteLink { get; set; } = "";
    public IReadOnlyList<string> WebsitePortraits { get; set; } = [];

    public BossSetup? Asked { get; private set; }

    public string? SetupProblem(BossSetup setup)
    {
        Asked = setup;
        if (ThrowOnSetup) throw new InvalidOperationException("This boss can't check a setup");
        return OnSetup != null ? OnSetup(setup) : Problem;
    }

    public BossType? Registered { get; private set; }
    public int ModelsToAdd { get; set; }
    public bool ThrowOnModels { get; set; }
    public Action<StubBoss>? OnModels { get; set; }

    public void SetRegistered(BossType boss) => Registered = boss;

    /// <summary>Why it wasn't added, as <c>ModCustomBoss.RegistrationProblem</c> has it</summary>
    public string? Refused { get; private set; }

    public void SetRefused(string problem) => Refused = problem;

    public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel)
    {
        OnModels?.Invoke(this);
        if (ThrowOnModels) throw new InvalidOperationException("This boss can't make its models");
        return ModelsToAdd;
    }
}

/// <summary>
/// The file the website reads for a boss a mod adds (#374): <see cref="BossWebData"/> writes the boss's name, rating and the
/// numbers of its tiers, with its skulls evenly spaced
/// </summary>
public class BossApiWebDataTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var boss = new StubBoss {BossName = "Webbloon", OwnSkulls = 3, EliteOwnSkulls = 2, WebsiteHidden = true, WebsiteColour = "#112233",
            WebsiteLink = "https://example.test/webbloon", WebsitePortraits = ["Webbloon.webp"]};
        var json = Api.Testing.BossWebData.Data(boss);
        Assert(Api.Testing.BossWebData.FileName("Webbloon") == "modbosses/webbloon.json", "The file is named for the boss, in lower case");
        Assert((string?) json["name"] == "Webbloon" && (string?) json["host"] == "Bloonarius" && (string?) json["mod"] == "Stub Mod",
            "The file has the name, host and mod");
        Assert((bool) json["hidden"]! && (string?) json["colour"] == "#112233", "The file says it is hidden and has its colour");
        Assert((string?) json["displayName"] == "Webbloon" && (string?) json["link"] == "https://example.test/webbloon" &&
               json["portraits"]!.Count() == 1, "The file has the display name (the name when there is none), the link and the portraits");
        Assert((double) json["rating"]!["weight"]! == 0.9 && (int) json["rating"]!["skulls"]! == 3 && (int) json["rating"]!["eliteSkulls"]! == 2,
            "The file has the rating");
        var normal = (Newtonsoft.Json.Linq.JArray) json["normal"]!;
        var elite = (Newtonsoft.Json.Linq.JArray) json["elite"]!;
        Assert(normal.Count == 5 && elite.Count == 5, "Five tiers, normal and Elite");
        Assert((float) normal[2]["health"]! == 30 && (float) normal[2]["speed"]! == 1f, "A tier has its health and speed");
        Assert(string.Join(",", normal[0]["skulls"]!.Select(percent => (float) percent)) == "0.75,0.5,0.25", "Normal skulls are evenly spaced");
        Assert(elite[0]["skulls"]!.Count() == 2, "Elite has its own number of skulls");
        yield break;
    }
}

/// <summary>
/// The hooks CBC calls are the members of <see cref="IBossHooks"/> and <see cref="IBossPresentation"/>, and a boss mod
/// overrides the ones of <see cref="ModCustomBoss"/>. The interfaces have default bodies, so a hook that drifted apart (a new
/// parameter, another return type, one added to the interface only) would still compile, and CBC would call the default
/// where the boss's own was meant: no test that gives a boss hooks of its own would notice. Every member of both
/// must be a virtual member that <see cref="ModCustomBoss"/> declares itself, and every hook it declares must be one of them.
/// </summary>
public class BossApiContractTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var listed = new HashSet<string>();
        foreach (var contract in new[] {typeof(IBossHooks), typeof(IBossPresentation)})
        {
            var map = typeof(ModCustomBoss).GetInterfaceMap(contract);
            Assert(map.InterfaceMethods.Length > 0, $"{contract.Name} has members");
            for (var i = 0; i < map.InterfaceMethods.Length; i++)
            {
                var wanted = map.InterfaceMethods[i];
                var found = map.TargetMethods[i];
                listed.Add(wanted.Name);
                Assert(found.DeclaringType == typeof(ModCustomBoss),
                    $"{contract.Name}.{wanted.Name} is only the interface's own: ModCustomBoss has no member that matches it, so a boss that overrides it is never called");
                Assert(found.IsVirtual && !found.IsFinal, $"{wanted.Name} of ModCustomBoss can be overridden");
            }
        }

        // The other way: a hook a boss mod can override that CBC never calls would do nothing
        var hookNames = new[] {"ChangeMatchModel", "ChangeExtraTier", "SaveState", "ShowMapLook", "HideMapLook", "PortraitSprite", "HudIconSprite"};
        foreach (var method in typeof(ModCustomBoss).GetMethods(System.Reflection.BindingFlags.Public |
                                                                 System.Reflection.BindingFlags.Instance |
                                                                 System.Reflection.BindingFlags.DeclaredOnly))
        {
            if (!method.IsVirtual || method.IsSpecialName) continue;
            var isHook = (method.Name.StartsWith("On") && method.Name.Length > 2 && char.IsUpper(method.Name[2])) ||
                         hookNames.Contains(method.Name);
            if (!isHook) continue;
            Assert(listed.Contains(method.Name),
                $"ModCustomBoss.{method.Name} looks like a hook but is in neither IBossHooks nor IBossPresentation: CBC would never call it");
        }

        yield break;
    }
}

/// <summary>
/// What <see cref="BossApi"/> does with bosses that are good, broken or clash: a good one is added with everything it said,
/// a broken one is refused with a message and never throws, and none of them stops the next. Each test has a list of its
/// own, so none of it reaches the real one.
/// </summary>
public class BossApiRegistrationTest : CustomBossTest
{
    private const string CbcVersion = "2.18.0";

    protected override IEnumerator Run()
    {
        // A good boss is added with its name, host, rating and availability, and is told its value
        var registry = new BossRegistry();
        var api = new BossApi(registry);
        var good = new StubBoss {BossName = "Alpha", Host = BossType.Vortex, SourceName = "Alpha Mod"};
        Assert(api.Register(good, CbcVersion), "A good boss is added");
        AssertEquals(good.Refused, null, "It is told no problem");
        var info = registry.Info("Alpha");
        AssertNotNull(info, "It is on the list");
        AssertEquals(good.Registered, info!.Id, "It was told its value");
        AssertEquals(info.Host, BossType.Vortex, "Its host");
        AssertEquals(info.Source, "Alpha Mod", "Its mod");
        AssertEquals(info.Rating, new BossRating(0.9, 0.25, 3, 6), "Its rating");
        AssertEquals(api.Find(info.Id), good, "Its definition is kept");
        Assert(registry.IsAvailable(info.Id), "Available when it says so");
        good.IsAvailable = false;
        Assert(!registry.IsAvailable(info.Id), "Not available when it says no");

        // The same boss again is the same boss, not a second one with a taken name
        var count = registry.Ids.Length;
        Assert(api.Register(good, CbcVersion), "The same boss twice is still added");
        AssertEquals(registry.Ids.Length, count, "No second boss from the same instance");

        // Broken bosses are refused, and none of them throws or stops the next
        var broken = new (string What, StubBoss Boss)[]
        {
            ("a newer API than this CBC has", new StubBoss {BossName = "Newer", ApiVersion = CbcApi.Version + 1}),
            ("API version 0", new StubBoss {BossName = "Zero", ApiVersion = 0}),
            ("a CBC newer than this", new StubBoss {BossName = "Needy", MinCbcVersion = "99.0.0"}),
            ("a lowest CBC that is no version", new StubBoss {BossName = "Odd", MinCbcVersion = "later"}),
            ("a health table of 4", new StubBoss {BossName = "Short", TierHealth = [1, 2, 3, 4]}),
            ("health 0", new StubBoss {BossName = "Zeroed", EliteTierHealth = [1, 2, 0, 4, 5]}),
            ("no speed", new StubBoss {BossName = "Still", TierSpeed = [1, 1, 1, 0, 1]}),
            ("a null table", new StubBoss {BossName = "Empty", TierHealth = null!}),
            ("a health table for the extra tiers of 4", new StubBoss {BossName = "Stubby", ExtraTierHealth = [1, 2, 3, 4]}),
            ("an extra tier with no health", new StubBoss {BossName = "Hollow", EliteExtraTierHealth = [1, 2, 0, 4, 5]}),
            ("an extra tier with no speed", new StubBoss {BossName = "Frozen", ExtraTierSpeed = [1, 1, 0, 1, 1]}),
            ("a name that ends with a digit", new StubBoss {BossName = "Spike2"}),
            ("an empty name", new StubBoss {BossName = ""}),
            ("a game boss's name", new StubBoss {BossName = "lych"}),
            ("a taken name", new StubBoss {BossName = "ALPHA"}),
            ("a host the game doesn't have", new StubBoss {BossName = "Hosted", Host = (BossType) 77}),
            ("a host that can't be one", new StubBoss {BossName = "Segmented", Host = BossType.Diamondback}),
            ("a name the game's own bloons have", new StubBoss {BossName = "Tombstone"}),
            // Numbers that would put every setup with it at 1 or 10 stars, and names the models or round sets can't have (#420)
            ("a difficulty weight that is no number", new StubBoss {BossName = "Unrated", DifficultyWeight = double.NaN}),
            ("an endless difficulty weight", new StubBoss {BossName = "Endless", DifficultyWeight = double.PositiveInfinity}),
            ("a skull weight below 0", new StubBoss {BossName = "Skulless", SkullWeight = -0.1}),
            ("Elite skulls past the limit", new StubBoss {BossName = "Skullful", EliteOwnSkulls = CbcApi.MaxOwnSkulls + 1}),
            ("spaces around its name", new StubBoss {BossName = " Padded "}),
            ("the game's round set's name", new StubBoss {BossName = "Default"}),
        };
        foreach (var (what, boss) in broken)
        {
            Assert(!api.Register(boss, CbcVersion), $"A boss with {what} is refused");
            AssertEquals(boss.Registered, null, $"A boss with {what} is not told a value");
            Assert(!string.IsNullOrEmpty(boss.Refused), $"A boss with {what} is told why");
        }

        AssertEquals(registry.Ids.Length, count, "Nothing broken got on the list");

        // Every bloon of the game with a tier at the end of its name is a boss or on the list of names a boss can't have, so
        // one an update brings shows up here
        var tiered = new List<string>();
        foreach (var bloon in Il2CppAssets.Scripts.Unity.Game.instance.model.bloons)
        {
            var stem = bloon.id.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            if (stem.EndsWith("Elite")) stem = stem[..^"Elite".Length];
            // An installed boss mod's boss and minions are its own
            if (BossRegistry.Default.Infos.Any(boss => stem.StartsWith(boss.Name) && (boss.IsMod || stem == boss.Name))) continue;
            if (bloon.id.EndsWith('1') && BossRegistry.NameProblem(stem) == null) tiered.Add(bloon.id);
        }

        Assert(tiered.Count == 0, $"Bloons of the game a boss's name could collide with: {string.Join(", ", tiered)}");

        // A boss whose own code throws is refused too, wherever it throws
        var throwing = new ThrowingBoss();
        Assert(!api.Register(throwing, CbcVersion), "A boss that throws when asked its name is refused");
        var late = new StubBoss {BossName = "Omega"};
        Assert(api.Register(late, CbcVersion), "A good boss after the broken ones is still added");
        Assert(registry.Info("Omega") != null, "Omega is on the list");

        // Availability that throws is "no", not a crash
        var shaky = new StubBoss {BossName = "Shaky"};
        api.Register(new ShakyAvailability(shaky), CbcVersion);
        var shakyInfo = registry.Info("Shaky");
        AssertNotNull(shakyInfo, "Shaky is on the list");
        Assert(!registry.IsAvailable(shakyInfo!.Id), "A check that throws means not available");

        // Rounds: a set that can't be read refuses the boss, a good one is the boss's own and is asked for when needed
        var good2 = new StubBoss {BossName = "Rounded", RoundSetJson = "{\"rounds\":[{\"roundNumber\":1,\"bloonGroups\":[{\"bloon\":\"Red\",\"count\":1,\"start\":0,\"duration\":0}]}]}"};
        Assert(api.Register(good2, CbcVersion), "A boss with rounds is added");
        AssertNotNull(registry.BossWithRoundSet("rounded"), "Its round set is its own");
        Assert(!api.Register(new StubBoss {BossName = "Garbled", RoundSetJson = "not json"}, CbcVersion), "Unreadable rounds refuse the boss");
        Assert(!api.Register(new StubBoss {BossName = "Hollow", RoundSetJson = "{\"rounds\":[]}"}, CbcVersion), "A set without rounds refuses the boss");
        Assert(registry.Info("Garbled") == null && registry.Info("Hollow") == null, "Neither is on the list");

        // Random: the weight is passed on, and 0 keeps the boss out
        var heavy = new StubBoss {BossName = "Heavy", RandomWeight = 4};
        var quiet = new StubBoss {BossName = "Quiet", RandomWeight = 0};
        api.Register(heavy, CbcVersion);
        api.Register(quiet, CbcVersion);
        AssertEquals(registry.RandomPool().Count(boss => boss == heavy.Registered), 4, "Weight 4 is four tickets");
        Assert(!registry.RandomPool().Contains(quiet.Registered!.Value), "Weight 0 is out of Random");

        // Problems: a boss that is off, or says its setup has a problem, or throws, stops the setup; others don't
        var checkApi = new BossApi(new BossRegistry());
        var plain = new StubBoss {BossName = "Plain"};
        var fussy = new StubBoss {BossName = "Fussy", Problem = "No Fussy on a Sunday"};
        var off = new StubBoss {BossName = "Offline", IsAvailable = false};
        var offOwn = new StubBoss {BossName = "Offown", IsAvailable = false, Problem = "Offown is switched off"};
        var thrower = new StubBoss {BossName = "Thrower", ThrowOnSetup = true};
        foreach (var boss in new[] {plain, fussy, off, offOwn, thrower}) checkApi.Register(boss, CbcVersion);
        BossOptions With(StubBoss boss) => new() {Boss = boss.Registered!.Value};
        AssertEquals(checkApi.Problem(new BossOptions {Boss = BossType.Lych}), null, "A game boss has no problem");
        AssertEquals(checkApi.Problem(With(plain)), null, "A boss with nothing to say has no problem");
        AssertEquals(checkApi.Problem(With(fussy)), "No Fussy on a Sunday", "Its own problem");
        Assert(checkApi.Problem(With(off))?.Contains("Offline") == true, "A boss that is off gets the general text with its name");
        AssertEquals(checkApi.Problem(With(offOwn)), "Offown is switched off", "A boss that is off says so in its own words");
        Assert(checkApi.Problem(With(thrower)) != null, "A check that throws blocks the setup");

        // What a boss is told about the setup (#397): its own view of it, the mode too
        var mixed = With(plain) with {Elite = true, Tiers = 3, TierBosses = "Lych,,RandomElite"};
        checkApi.Problem(mixed, BossOptions.ChimpsMode);
        var asked = AssertNotNull(plain.Asked, "The boss was asked")!;
        AssertEquals(asked.Tiers, 3, "The tiers");
        Assert(asked.IsChimps, "Played in CHIMPS");
        Assert(asked.Uses(plain.Registered!.Value), "It uses the boss");
        AssertEquals(asked.BossOf(1), BossType.Lych, "A tier with a boss of its own");
        Assert(!asked.IsElite(1) && !asked.IsRandom(1), "Chosen, and not Elite");
        AssertEquals(asked.BossOf(2), plain.Registered!.Value, "A tier that follows the setup");
        Assert(asked.IsElite(2), "Follows the setup's Elite");
        Assert(asked.IsRandom(3) && asked.IsElite(3), "A Random Elite tier");
        checkApi.Problem(With(plain));
        Assert(!plain.Asked!.IsChimps, "Not CHIMPS without the mode");
        yield break;
    }

    /// <summary>A boss that throws the moment it is asked anything</summary>
    private sealed class ThrowingBoss : IBossDefinition
    {
        private static T Throw<T>() => throw new InvalidOperationException("This boss throws");
        public string BossName => Throw<string>();
        public BossType Host => Throw<BossType>();
        public int ApiVersion => Throw<int>();
        public string MinCbcVersion => Throw<string>();
        public IReadOnlyList<int> TierHealth => Throw<IReadOnlyList<int>>();
        public IReadOnlyList<int> EliteTierHealth => Throw<IReadOnlyList<int>>();
        public IReadOnlyList<float> TierSpeed => Throw<IReadOnlyList<float>>();
        public IReadOnlyList<float> EliteTierSpeed => Throw<IReadOnlyList<float>>();
        public bool IsAvailable => Throw<bool>();
        public double DifficultyWeight => Throw<double>();
        public double SkullWeight => Throw<double>();
        public int OwnSkulls => Throw<int>();
        public int EliteOwnSkulls => Throw<int>();
        public string SourceName => Throw<string>();
        public void SetRegistered(BossType boss) => Throw<int>();
        public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel) => Throw<int>();
    }

    /// <summary>A good boss whose <c>IsAvailable</c> throws</summary>
    private sealed class ShakyAvailability(StubBoss inner) : IBossDefinition
    {
        public string BossName => inner.BossName;
        public BossType Host => inner.Host;
        public int ApiVersion => inner.ApiVersion;
        public string MinCbcVersion => inner.MinCbcVersion;
        public IReadOnlyList<int> TierHealth => inner.TierHealth;
        public IReadOnlyList<int> EliteTierHealth => inner.EliteTierHealth;
        public IReadOnlyList<float> TierSpeed => inner.TierSpeed;
        public IReadOnlyList<float> EliteTierSpeed => inner.EliteTierSpeed;
        public bool IsAvailable => throw new InvalidOperationException("Can't tell");
        public double DifficultyWeight => inner.DifficultyWeight;
        public double SkullWeight => inner.SkullWeight;
        public int OwnSkulls => inner.OwnSkulls;
        public int EliteOwnSkulls => inner.EliteOwnSkulls;
        public string SourceName => inner.SourceName;
        public void SetRegistered(BossType boss) => inner.SetRegistered(boss);
        public int AddToGameModel(Il2CppAssets.Scripts.Models.GameModel gameModel) => inner.AddToGameModel(gameModel);
    }
}

/// <summary>
/// The models of the bosses on a list: each boss is asked in name order, a boss that is off still gets its models (the
/// Boss Creator reads them), and one that throws is skipped without stopping the others and can't be played until its
/// models can be added
/// </summary>
public class BossApiModelsTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var registry = new BossRegistry();
        var api = new BossApi(registry);
        var asked = new List<string>();
        var bravo = new StubBoss {BossName = "Bravo", ModelsToAdd = 4, IsAvailable = false, OnModels = boss => asked.Add(boss.BossName)};
        var broken = new StubBoss {BossName = "Charlie", ThrowOnModels = true, OnModels = boss => asked.Add(boss.BossName)};
        var alpha = new StubBoss {BossName = "Alpha", ModelsToAdd = 3, OnModels = boss => asked.Add(boss.BossName)};
        foreach (var boss in new[] {bravo, broken, alpha}) Assert(api.Register(boss, "2.18.0"), $"{boss.BossName} is added");

        var added = api.AddModelsTo(Il2CppAssets.Scripts.Unity.Game.instance.model);
        AssertEquals(string.Join(",", asked), "Alpha,Bravo,Charlie", "Asked in name order, whatever the registration order");
        AssertEquals(added, 7, "A boss that throws doesn't stop the others, and one that is off still gets its models");

        // Without its models the boss can't be picked or played, so no match starts without its boss (#390)
        var charlie = broken.Registered!.Value;
        var setup = new BossOptions {Boss = charlie};
        Assert(!registry.IsAvailable(charlie), "A boss whose models failed is not available");
        Assert(!registry.Available().Contains(charlie) && !registry.RandomPool().Contains(charlie), "Not listed, and not in Random");
        Assert(api.Problem(setup)?.Contains("Charlie") == true, "A setup with it can't be played");
        Assert(registry.IsAvailable(alpha.Registered!.Value), "The others are as they were");

        broken.ThrowOnModels = false;
        api.AddModelsTo(Il2CppAssets.Scripts.Unity.Game.instance.model);
        Assert(registry.IsAvailable(charlie), "Available again when its models can be added");
        AssertEquals(api.Problem(setup), null, "And its setup can be played");
        yield break;
    }
}
