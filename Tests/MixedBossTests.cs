using System;
using System.Collections;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using CustomBossChallenge.Menus;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using Object = UnityEngine.Object;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The bosses per tier know every boss of the game, in the game's order, and give each tier its own models
/// </summary>
public class MixedBossModelTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        AssertEquals(string.Join(",", TierBossMath.VanillaBosses), string.Join(",", Enum.GetNames<BossType>()),
            "TierBossMath.VanillaBosses must be the game's bosses in order");

        var options = new BossOptions
            {Boss = BossType.Vortex, Elite = true, Tiers = 8, TierBosses = "Lych,,Random,PhayzeElite,,Diamondback,LychElite"}.Sanitized();
        AssertEquals(options.BossId(1), "Lych1", "Tier with a boss of its own");
        AssertEquals(options.BossId(2), "VortexElite2", "Tier that follows the setup");
        AssertEquals(options.BossId(3), "VortexElite3", "A Random tier has the setup's boss before the game starts");
        AssertEquals(options.BossId(4), "PhayzeElite4", "Elite tier");
        AssertEquals(options.SourceId(7), "LychElite5", "An extra tier is made from tier 5 of its own boss");
        AssertEquals(options.SourceId(8), "VortexElite5", "Extra tiers past the list follow the setup");
        Assert(options.HasRandom, "The setup has a Random tier");

        var game = Game.instance.model;
        AssertEquals(ExtraTiers.MissingVanillaTier(game, options), null, "Every tier has a source model");
        var tier7 = ExtraTiers.CreateTier(game.GetBloon(options.SourceId(7)), options, 7);
        AssertEquals(tier7.id, "LychElite7", "Extra tier id");
        AssertEquals(tier7.baseId, game.GetBloon("LychElite5").baseId, "Extra tier base");

        var resolved = options.ResolveRandom(new System.Random(1));
        Assert(!resolved.HasRandom, $"Resolved options still have Random: {resolved.TierBosses}");
        AssertEquals(resolved.BossId(1), "Lych1", "Resolving keeps chosen bosses");
        AssertEquals(resolved.BossId(2), "VortexElite2", "Resolving fills in the setup's boss");
        Assert(resolved.BossId(3).EndsWith("3") && !resolved.BossId(3).Contains("Elite"), $"Random keeps its Elite: {resolved.BossId(3)}");
        AssertEquals(resolved.RandomTiers, "3", "Resolving remembers which tiers were Random");
        Assert(resolved.WasRandom(3) && !resolved.WasRandom(1), "Only tier 3 was Random");
        AssertEquals(new BossOptions().ResolveRandom(new System.Random(1)), new BossOptions(), "A single boss setup stays as it is");

        // Each tier's own speed and health go on top of Speed per Tier and Health per Tier
        var values = new BossOptions {Tiers = 2, SpeedPerTier = 10, TierBosses = "Lych@150/200,Lych"}.Sanitized();
        var source = game.GetBloon("Lych1");
        var scaled = source.Clone().Cast<Il2CppAssets.Scripts.Models.Bloons.BloonModel>();
        TierScaling.Scale(scaled, TierScaling.Values.Of(source), values, 1);
        Assert(Approximately(scaled.speed, source.speed * 1.5f), $"Tier 1 at 150 % speed: {scaled.speed} vs {source.speed}");
        AssertEquals(scaled.maxHealth, source.maxHealth * 2, "Tier 1 at 200 % health");
        AssertEquals(values.TierSpeedFactor(2), 1.0, "A tier without its own values is normal");
        AssertEquals(new BossOptions().TierHealthFactor(1), 1.0, "Without a boss per tier there are no tier values");

        AssertEquals(BossMode.DefaultName(options), BossMode.MixedName, "Name of a mixed setup");
        Assert(BossMode.IsDefaultName(BossMode.MixedName), "The mixed name is a default name");
        yield break;
    }
}

/// <summary>
/// Setups with a different boss per tier are shared as version 3 codes and read back the same
/// </summary>
public class MixedBossCodeTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 4, TierBosses = "LychElite,,RandomElite,Diamondback", SpeedPerTier = 10};
        var dcm = BossMode.DefaultDcm(options);
        var code = SetupCode.Encode(options, dcm);
        Assert(code.StartsWith(SetupCode.Version3Prefix), $"A mixed setup must be a version 3 code: {code}");
        Assert(SetupCode.TryDecode(code, out var read, out _, out var problem), $"The code did not load: {problem}");
        AssertEquals(read, options, "Options read from the code");

        var empty = options with {TierBosses = ""};
        Assert(SetupCode.TryDecode(SetupCode.Encode(empty, dcm), out var readEmpty, out _, out _), "Code with every tier following");
        AssertEquals(readEmpty.TierBosses, "", "\"Different boss per tier\" stays on with every tier following the setup");

        Assert(SetupCode.Encode(options with {TierBosses = null}, dcm).StartsWith(SetupCode.Version2Prefix),
            "Without bosses per tier the code stays version 2");

        // The bosses a game picked for its Random tier are a version 7 code, which keeps them and which tier was
        // Random (#270); a game of it keeps them, and the tier stays a secret until its boss arrives
        var picked = options.ResolveRandom(new System.Random(3));
        var pickedCode = SetupCode.Encode(picked, dcm);
        // Version 8 when Random picked a boss a mod adds (#363)
        Assert(pickedCode.StartsWith(SetupCode.PrefixFor(picked)) && CodeFormat.HoldsRandomTiers(pickedCode),
            $"The bosses a game picked must be a version 7 code: {pickedCode}");
        Assert(SetupCode.TryDecode(pickedCode, out var readPicked, out _, out _), "The version 7 code did not load");
        AssertEquals(readPicked, picked, "The bosses a game picked, read from the code");
        Assert(readPicked.WasRandom(3) && !readPicked.HasRandom, $"Tier 3 was Random and has its boss: {readPicked.TierBosses}");
        AssertEquals(BossGameLauncher.Resolve(readPicked), picked, "A game of the code has the same bosses");
        Assert(SetupCode.TryDecode(SetupCode.Version6Prefix + pickedCode[SetupCode.PrefixLength..], out var asVersion6, out _, out _),
            "The same contents read as version 6");
        AssertEquals(asVersion6.RandomTiers, null, "Version 6 drops which tiers were Random, like older versions did");

        // A game with bosses per tier is continued with the same bosses, from a file older versions leave alone
        var store = new ContinueStore(System.IO.Path.Combine(TempFolder, "Mixed", "Continue.json"));
        var resolved = options.ResolveRandom(new System.Random(7));
        store.Save(resolved, dcm, new[] {new RoundSnapshot(35, 1, "not json")});
        Assert(System.IO.File.ReadAllText(store.FilePath).Contains($"\"Version\": {ContinueStore.MixedVersion}"),
            "A game with bosses per tier is saved as version 2");
        var load = store.Load();
        AssertEquals(load.Lost?.Options ?? load.Game?.Options, resolved, "Bosses per tier after reading the file back");
        store.Save(options with {TierBosses = null}, dcm, Array.Empty<RoundSnapshot>());
        Assert(System.IO.File.ReadAllText(store.FilePath).Contains($"\"Version\": {ContinueStore.SingleBossVersion}"),
            "A game with one boss stays version 1, which older versions can continue");
        yield break;
    }
}

/// <summary>
/// A real game with a different boss per tier, an Elite one, one that follows the setup and extra tiers: each tier
/// spawns its own boss, the game's boss type follows the tiers, and the game is won with the last one
/// </summary>
[FullSuiteOnly("plays a five-tier game to the end")]
public class MixedBossGameTest : CustomBossTest
{
    public const float TimeoutSeconds = 420;

    protected override IEnumerator Run()
    {
        // The strong test tower can't damage Dreadbloon, so it isn't in the line-up. Some tiers have speed, health and
        // skulls of their own. Tier 4 was Random, so the game picked its boss and keeps it a secret until it arrives.
        var options = new BossOptions
        {
            Tiers = 6, HealthPerTier = 10, SpawnRounds = "40,43,46,49,52,55",
            TierBosses = "Lych#2,@150/80,Diamondback@60/150#60%;30%,VortexElite,Phayze@200/100,Blastapopoulos#0",
            RandomTiers = "4"
        };
        var dcm = BaseDcm();
        dcm.startRules.round = 39;
        dcm.startRules.lives = dcm.startRules.maxLives = 5000;
        dcm.bloonModifiers.healthMultipliers.boss = 0.05f;
        dcm.disableMK = true;
        // As if continued: the victory screen offers a code with these bosses (#270)
        LastGame.Remember(null, options, dcm);
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, options));

        var gameModel = InGame.instance.GetGameModel();
        Assert(ExtraTiers.HasAllTiers(gameModel, options), "The match is missing boss tier models");
        AssertScaledTiers(gameModel, options);
        AssertEquals(gameModel.bossBloonType, "Lych", "The game starts as the first tier's boss");
        float[]? Skulls(int tier) => SkullModifier.GetSkulls(gameModel.GetBloon(options.BossId(tier)));
        Assert(SameValues(Skulls(1), SkullMath.EvenlySpaced(2)), $"Tier 1 has its own 2 skulls: {Show(Skulls(1))}");
        AssertEquals(Skulls(2)?.Length, 3, "Tier 2 keeps Bloonarius's own skulls");
        Assert(SameValues(Skulls(3), new[] {0.6f, 0.3f}), $"Tier 3 has its own list: {Show(Skulls(3))}");
        AssertEquals(Skulls(4)?.Length, 7, "Tier 4 keeps Elite Vortex's own skulls");
        AssertEquals(Skulls(6)?.Length, 0, "The extra tier 6 has no skulls");
        AssertEquals(SkullModifier.GetSkulls(gameModel.GetBloon("Lych2"))?.Length, 5, "Lych's other tiers keep their skulls");

        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        ExtraTierGameTest.PlaceStrongTower(gameModel.GetTowerFromId("DartMonkey"));
        InGame.instance.bridge.SetFastForward(true);

        var highestTier = 0;
        (float At, int Tier, BossType Boss)? presentation = null;
        var presented = 0;
        // After a defeat the map keeps the beaten boss's effects until the next round starts, then shows the next one's
        var defeated = 0;
        (int Round, int Tier)? beaten = null;
        float? nextRoundAt = null;
        var early = 0;
        var secretKept = 0;
        var countdowns = 0;
        var skulls = Array.Empty<float>();
        var passed = 0;
        var start = Time.realtimeSinceStartup;
        var logged = start;
        while (!InGame.instance.bridge.Simulation.gameWon)
        {
            if (InGame.instance.bridge.Simulation.GameOver) Fail($"The game was lost on round {InGame.instance.bridge.GetCurrentRound() + 1}, tier {highestTier}");
            if (Time.realtimeSinceStartup - start > TimeoutSeconds) Fail($"No victory after {TimeoutSeconds}s; highest tier {highestTier}. {RankedTimerTest.Where()}");
            // The whole test takes about a minute: a match that stands still says what it looks like, every 10 s (#482)
            if (Time.realtimeSinceStartup - start > 90 && Time.realtimeSinceStartup - logged > 10)
            {
                logged = Time.realtimeSinceStartup;
                Log($"still playing tier {highestTier} after {logged - start:0}s: {RankedTimerTest.Where()}");
            }

            if (manager.CurrentBossTier > highestTier && manager.CurrentBoss != null)
            {
                if (highestTier > 0) AssertEquals(passed, skulls.Length, $"Tier {highestTier} used every one of its skulls");
                highestTier = manager.CurrentBossTier;
                var (boss, elite) = options.BossOf(highestTier);
                AssertEquals(manager.CurrentBoss.bloonModel.id, options.BossId(highestTier), "Spawned boss");
                AssertEquals(manager.sim.model.bossBloonType, boss.ToString(), $"Boss type during tier {highestTier}");
                AssertEquals(manager.sim.model.bossEliteMode, elite, $"Elite during tier {highestTier}");
                AssertEquals(InGameData.CurrentGame.bossData.bossBloon, boss, $"Boss data during tier {highestTier}");
                Log($"tier {highestTier}: {manager.CurrentBoss.bloonModel.id}");
                CheckHud(options, highestTier, boss, elite);
                presentation = (Time.realtimeSinceStartup + 1, highestTier, boss);

                // The boss that spawned has the tier's own health and speed (AssertScaledTiers checked the models);
                // Phayze speeds itself up, so a boss may be faster but never slower
                var model = gameModel.GetBloon(options.BossId(highestTier));
                var spawned = manager.CurrentBoss.bloonModel;
                AssertEquals(spawned.maxHealth, model.maxHealth, $"Tier {highestTier}'s health");
                Assert(spawned.speed >= model.speed * 0.999f, $"Tier {highestTier} moves at {spawned.speed}, its tier {model.speed}");
                skulls = SkullModifier.GetSkulls(model)!.OrderByDescending(p => p).ToArray();
                passed = 0;
            }

            // The map's boss effects and the music follow the boss that arrived (#85), once they had a moment to load
            if (presentation is var (at, tier, presentedBoss) && Time.realtimeSinceStartup >= at)
            {
                presentation = null;
                var effects = Visuals.BossPresentation.MapEffects;
                Log($"tier {tier}: map effects {string.Join(", ", effects)}, music {Visuals.BossPresentation.MusicPlaying}");
                Assert(effects.Length > 0 && effects.All(effect => effect.StartsWith(BossList.Name(presentedBoss))),
                    $"Tier {tier}'s map effects are {presentedBoss}'s: {string.Join(", ", effects)}");
                Assert(Visuals.MysteryMapFx.Ambient == null && Visuals.MysteryMapFx.Track == null,
                    $"Tier {tier} arrived: no mystery effects (#285)");
                presented++;
            }

            if (CustomBossState.HighestDefeatedTier > defeated && CustomBossState.HighestDefeatedTier < options.Tiers)
            {
                defeated = CustomBossState.HighestDefeatedTier;
                beaten = (InGame.instance.bridge.GetCurrentRound(), defeated);
                nextRoundAt = null;
                var beatenBoss = BossList.Name(options.BossOf(defeated).Boss);
                Assert(Visuals.BossPresentation.MapEffects.All(effect => effect.StartsWith(beatenBoss)),
                    $"Right after tier {defeated} is beaten the map keeps {beatenBoss}'s effects: {BossPresentationTest.Names()}");
            }
            if (beaten is var (round, beatenTier) && InGame.instance.bridge.GetCurrentRound() > round)
            {
                nextRoundAt ??= Time.realtimeSinceStartup + 1;
                if (Time.realtimeSinceStartup >= nextRoundAt)
                {
                    beaten = null;
                    // A Random boss keeps its secret: the map has no boss effects until it arrives (#283)
                    var secret = options.WasRandom(beatenTier + 1) && manager.CurrentBoss == null;
                    var next = BossList.Name(options.BossOf(beatenTier + 1).Boss);
                    var effects = BossPresentationTest.Names();
                    Log($"tier {beatenTier} beaten on round {round + 1}, round {InGame.instance.bridge.GetCurrentRound() + 1}: {effects}" +
                        (manager.CurrentBoss == null ? ", next boss not here yet" : ""));
                    if (secret)
                    {
                        AssertEquals(effects, "", $"The round after tier {beatenTier} was beaten shows no boss effects before the Random tier {beatenTier + 1}");
                        // ...but the mystery effects in their place (#285)
                        var problem = MysteryMapFxTest.ShownProblem($"The round after tier {beatenTier} was beaten");
                        Assert(problem == null, problem ?? "");
                    }
                    else
                        Assert(Visuals.BossPresentation.MapEffects.All(effect => effect.StartsWith(next)),
                            $"The round after tier {beatenTier} was beaten shows {next}'s effects: {effects}");
                    if (manager.CurrentBoss == null)
                    {
                        var countdown = TierCountdownTest.CountdownProblem(beatenTier + 1, options.Tiers);
                        Assert(countdown == null, $"After tier {beatenTier}: {countdown}");
                        countdowns++;
                    }
                    if (manager.CurrentBoss == null && !secret) early++;
                    if (secret) secretKept++;
                }
            }

            // The boss uses each skull right where the tier puts it: the game holds its health there for the skull
            // effect. Several skulls can go at once when a hit takes more than the gap between them.
            var current = manager.CurrentBoss;
            var skull = current == null ? 0 : InGame.instance.bridge.GetCurrentBossSkull();
            if (current != null && skull > passed)
            {
                var health = current.health / (double) current.bloonModel.maxHealth;
                Log($"tier {highestTier}: skull {skull} of {skulls.Length} at {health:P2} health");
                Assert(skull <= skulls.Length, $"Tier {highestTier} used skull {skull}, but has only {skulls.Length}");
                Assert(skull - passed > 1 ? health <= skulls[skull - 1] + 0.005 : Math.Abs(health - skulls[skull - 1]) < 0.01,
                    $"Tier {highestTier} used skull {skull} at {health:P2} health, it is at {skulls[skull - 1]:P2}");
                passed = skull;
            }

            if (!InGame.instance.bridge.AreRoundsActive()) InGame.instance.bridge.StartRound();
            yield return null;
        }

        AssertEquals(highestTier, options.Tiers, "Victory must come with the last chosen tier");
        AssertEquals(passed, skulls.Length, $"Tier {highestTier} used every one of its skulls");
        Assert(presented >= options.Tiers - 1, $"The map effects were checked for {presented} tiers");
        Assert(early > 0, "The next boss's effects never came before the boss itself");
        AssertEquals(secretKept, 1, "The map hid the boss effects before the Random tier's boss");
        Assert(countdowns > 0, "The countdown to the next tier was never checked between bosses");

        Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossVictoryScreen? victory = null;
        yield return WaitFor(() => (victory = Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossVictoryScreen>()) != null,
            "Opening the victory screen", 60);
        yield return new WaitForSecondsRealtime(1);
        var lineupButton = victory!.transform.Find(Visuals.LineupButton.Name);
        Assert(lineupButton != null && lineupButton.gameObject.activeInHierarchy,
            "The victory screen of a game with a Random tier offers a code with its bosses");
        LastGame.Clear();
        yield return ToMainMenu();
        AssertEquals(Visuals.BossHud.Lineup, null, "The line-up is gone outside the game");
    }

    /// <summary>
    /// The boss panel's portrait, the banner and the line-up all show the tier that just spawned
    /// </summary>
    private void CheckHud(BossOptions options, int tier, BossType boss, bool elite)
    {
        var ui = AssertNotNull(Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.InGame.Races.BossUI>(), "No boss panel")!;
        Visuals.BossHud.ShowPortraits(ui);
        Visuals.BossHud.Update(now: true);
        var lineup = AssertNotNull(Visuals.BossHud.Lineup, $"No line-up during tier {tier}")!;
        Assert(lineup.gameObject.activeInHierarchy, "The line-up is shown");
        AssertEquals(Visuals.BossHud.Cells.Count, options.Tiers, "A line-up cell per tier");

        // The line-up is only drawn again when what it shows changes (#183); folding it does
        var refreshes = Visuals.BossHud.Refreshes;
        Visuals.BossHud.Update(now: true);
        AssertEquals(Visuals.BossHud.Refreshes - refreshes, 0, $"Line-up drawn again without a change during tier {tier}");
        if (tier == 1)
        {
            Visuals.BossHud.Fold!.Button.onClick.Invoke();
            Visuals.BossHud.Update(now: true);
            Visuals.BossHud.Fold!.Button.onClick.Invoke();
            Visuals.BossHud.Update(now: true);
            AssertEquals(Visuals.BossHud.Refreshes - refreshes, 2, "Folding and unfolding the line-up draws it again each time");
        }

        var banner = AssertNotNull(Visuals.BossHud.Banner, $"No banner for tier {tier}")!;
        Assert(banner.gameObject.activeSelf, $"The banner shows when tier {tier} arrives");
        var shownBanner = Visuals.BossHud.BannerText!.Text.Shown();
        var expectedBanner = ScreenText.Plain(Texts.TierArrives.T(tier, Visuals.BossHud.Name(boss, elite)));
        // Mod Helper's ModHelperText.SetText puts a space between Japanese or Chinese and a Latin word ("エリート Vortex") that
        // the translation doesn't have (setting TMP_Text.text directly leaves it out): compared without spaces
        AssertEquals(ScreenText.WithoutSpaces(shownBanner), ScreenText.WithoutSpaces(expectedBanner),
            $"Banner text of tier {tier}: shown '{shownBanner}', expected '{expectedBanner}'");

        if (!Visuals.BossHud.LineupShown) return;
        for (var i = 0; i < Visuals.BossHud.Cells.Count; i++)
        {
            var cell = Visuals.BossHud.Cells[i];
            AssertEquals(cell.Tick.gameObject.activeSelf, i + 1 <= CustomBossState.HighestDefeatedTier, $"Tick of tier {i + 1} during tier {tier}");
            AssertEquals(cell.Frame.gameObject.activeSelf, i + 1 == tier, $"Frame of tier {i + 1} during tier {tier}");

            // A Random tier still to come shows the die, with the Elite glow behind it when it is Elite
            var secret = options.WasRandom(i + 1) && i + 1 > tier;
            var glow = cell.Portrait.transform.parent.Find($"{Menus.BossEditorSection.EliteGlowName}{cell.Portrait.name}");
            AssertEquals(glow != null && glow.gameObject.activeSelf, secret && options.BossOf(i + 1).Elite,
                $"Die glow of tier {i + 1} during tier {tier}");
        }
    }
}

/// <summary>
/// The defeat screen of a game with Random tiers copies a code with the bosses Random picked (#270), one that a game
/// without Random tiers doesn't offer; the code is version 7 and reads back as those bosses
/// </summary>
public class MixedBossLineupTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var clipboard = "";
        Clipboard.Read = () => clipboard;
        Clipboard.Write = text => clipboard = text;
        try
        {
            var setup = new BossOptions {Tiers = 3, TierBosses = "Lych,RandomElite,Random", SpawnRounds = "40, 43, 46"}.Sanitized();
            var dcm = BaseDcm();
            dcm.startRules.round = 38;
            dcm.startRules.lives = dcm.startRules.maxLives = 1;
            var played = BossGameLauncher.Resolve(setup);
            LastGame.Remember(setup, played, dcm);
            Assert(LastGame.CanReplay(setup) && !LastGame.CanReplay(setup with {Tiers = 4}),
                "The Boss Creator offers the last game's bosses only for the setup that game was started from");
            yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, played));
            AssertEquals(LastGame.Lineup(CustomBossState.ActiveOptions)?.Options, played, "The game being played has the bosses to share");

            Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen? screen = null;
            yield return LoseAndOpenDefeatScreen(found => screen = found);
            var button = screen!.transform.Find(Visuals.LineupButton.Name);
            Assert(button != null && button.gameObject.activeInHierarchy, "The defeat screen offers a code with these bosses");
            button!.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Il2CppAssets.Scripts.Unity.UI_New.Popups.Popup? popup = null;
            yield return WaitForPopup(found => popup = found);
            // Version 8 when Random picked a boss a mod adds (#363)
            Assert(clipboard.StartsWith(SetupCode.PrefixFor(played)) && CodeFormat.HoldsRandomTiers(clipboard),
                $"A version 7 code was copied: {clipboard}");
            Assert(SetupCode.TryDecode(clipboard, out var read, out var readDcm, out _), "The copied code loads");
            AssertEquals(read, played, "The copied code has the bosses Random picked");
            AssertEquals(readDcm?.startRules.round, 38, "The copied code has the game's rules");
            yield return ClosePopup(popup!, true);

            // A game without Random tiers has nothing new to share
            LastGame.Remember(setup with {TierBosses = "Lych,Vortex,Phayze"}, setup with {TierBosses = "Lych,Vortex,Phayze"}, dcm);
            Visuals.LineupButton.Show(screen);
            Assert(!button.gameObject.activeSelf, "No code with these bosses for a game without Random tiers");
        }
        finally
        {
            LastGame.Clear();
            Clipboard.Reset();
        }

        yield return ToMainMenu();
    }
}

/// <summary>
/// Random tiers get their boss once, when the game is launched: a restart keeps them and goes back to tier 1's boss
/// </summary>
public class MixedBossRandomTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var options = new BossOptions {Tiers = 3, TierBosses = "Random,RandomElite,Random", SpawnRounds = "45"};
        var resolved = BossGameLauncher.Resolve(options);
        Assert(!resolved.HasRandom, $"Random tiers left: {resolved.TierBosses}");
        AssertEquals(resolved.BossOf(2).Elite, true, "A Random Elite tier stays Elite");
        AssertEquals(resolved.BossOf(1).Elite, false, "A Random tier stays normal");

        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(BaseDcm(), resolved));
        AssertEquals(CustomBossState.ActiveOptions, resolved, "The game is played with the resolved bosses");
        var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        manager.SpawnBoss(2, false);
        yield return new WaitForSecondsRealtime(1);
        AssertEquals(manager.CurrentBoss?.bloonModel.id, resolved.BossId(2), "Spawned tier 2");

        var simulation = InGame.instance.bridge.Simulation.Pointer;
        InGame.instance.RunRestart();
        var start = Time.realtimeSinceStartup;
        while (InGame.instance == null || InGame.instance.bridge?.Simulation == null ||
               InGame.instance.bridge.Simulation.Pointer == simulation)
        {
            if (Time.realtimeSinceStartup - start > 30) Fail("The game did not restart");
            yield return new WaitForSecondsRealtime(0.25f);
        }
        yield return new WaitForSecondsRealtime(1);

        AssertEquals(CustomBossState.ActiveOptions, resolved, "A restart keeps the bosses");
        var model = InGame.instance.bridge.Simulation.model;
        AssertEquals(model.bossBloonType, BossList.Name(resolved.BossOf(1).Boss), "After a restart the game is tier 1's boss again");
        AssertEquals(model.bossEliteMode, resolved.BossOf(1).Elite, "Elite after a restart");
        yield return ToMainMenu();
    }
}

/// <summary>
/// A boss Random picked stays a secret until it arrives (#283): before a Random first tier, and from the round after
/// the boss before a Random tier is beaten, the map has no boss effects, also after a restart, and the defeat screen shows a die, with the Elite glow for a Random Elite tier,
/// whether the game is lost before the first boss or between bosses
/// </summary>
[FullSuiteOnly("loses a game with Random tiers twice, with a restart")]
public class MixedBossSecretTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var resolved = BossGameLauncher.Resolve(new BossOptions {Tiers = 2, TierBosses = "Random,RandomElite", SpawnRounds = "40, 43"}.Sanitized());
        Assert(resolved.WasRandom(1) && resolved.WasRandom(2), $"Both tiers were Random: {resolved.RandomTiers}");
        var dcm = BaseDcm();
        dcm.startRules.round = 38;
        dcm.startRules.lives = dcm.startRules.maxLives = 1;
        yield return LoadIntoGame(BossGameLauncher.BuildInGameData(dcm, resolved));

        // The die to compare the defeat screen's portrait with, once its sprite has loaded
        var die = BTD_Mod_Helper.Api.Components.ModHelperImage.Create(new BTD_Mod_Helper.Api.Components.Info("SecretTestDie"),
            BTD_Mod_Helper.Api.Enums.VanillaSprites.RandomIcon);
        try
        {
            // The game adds its boss effects a moment after the map loads
            yield return new WaitForSecondsRealtime(3);
            AssertNoEffects("Before the first tier");

            Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen? screen = null;
            yield return LoseAndOpenDefeatScreen(found => screen = found);
            AssertDie(screen!, die.Image, resolved, 1);

            // A restart keeps the secret
            var simulation = InGame.instance.bridge.Simulation.Pointer;
            InGame.instance.RunRestart();
            var start = Time.realtimeSinceStartup;
            while (InGame.instance == null || InGame.instance.bridge?.Simulation == null ||
                   InGame.instance.bridge.Simulation.Pointer == simulation || InGame.instance.bridge.Simulation.GameOver)
            {
                if (Time.realtimeSinceStartup - start > 30) Fail("The game did not restart");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(3);
            AssertNoEffects("After a restart");

            // Tier 1 arrives: its effects show
            var manager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
            manager.SpawnBoss(1, false);
            yield return new WaitForSecondsRealtime(1.5f);
            var first = BossList.Name(resolved.BossOf(1).Boss);
            Assert(!Patches.MixedBosses.PresentedHidden, "The map shows the boss effects once tier 1 arrives");
            Assert(Visuals.BossPresentation.MapEffects.Length > 0 && Visuals.BossPresentation.MapEffects.All(effect => effect.StartsWith(first)),
                $"Tier 1's map effects are {first}'s: {BossPresentationTest.Names()}");
            Assert(Visuals.MysteryMapFx.Ambient == null && Visuals.MysteryMapFx.Track == null, "No mystery effects once tier 1 arrives");
            AssertEquals(Visuals.BossHud.DefeatSecretTier(), 0, "Tier 1 is no secret once it arrived");

            // Lost between bosses, before the Random Elite tier 2 arrives
            manager.CurrentBoss?.Destroy();
            CustomBossState.OnBossDefeated(1);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert(!Patches.MixedBosses.PresentedHidden && Visuals.BossPresentation.MapEffects.All(effect => effect.StartsWith(first)),
                $"Right after tier 1 is beaten the map keeps its effects: {BossPresentationTest.Names()}");
            // The next round: no boss effects before the Random tier 2 (what the round start patch calls)
            Patches.MixedBosses.OnRoundStart();
            AssertNoEffects("The round after tier 1 is beaten");
            yield return LoseAndOpenDefeatScreen(found => screen = found);
            AssertNoEffects("Lost before tier 2");
            AssertDie(screen!, die.Image, resolved, 2);
        }
        finally
        {
            Object.Destroy(die.gameObject);
        }

        yield return ToMainMenu();
    }

    private void AssertNoEffects(string when)
    {
        Assert(Patches.MixedBosses.PresentedHidden, $"{when} the map hides the boss effects");
        Assert(Visuals.BossPresentation.MapEffectCount > 0, $"{when} the map still has the game's boss effects, switched off");
        AssertEquals(BossPresentationTest.Names(), "", $"{when} the map shows no boss effects");
        // The mystery effects in their place (#285)
        var problem = MysteryMapFxTest.ShownProblem(when);
        Assert(problem == null, problem ?? "");
    }

    private void AssertDie(Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen screen, UnityEngine.UI.Image die,
        BossOptions options, int tier)
    {
        var (boss, elite) = options.BossOf(tier);
        AssertEquals(Visuals.BossHud.DefeatSecretTier(), tier, $"Tier {tier} is still a secret");
        Log($"tier {tier} ({boss}{(elite ? " Elite" : "")}): defeat screen portrait {screen.bossIcon.sprite?.name}, die {die.sprite?.name}");
        Assert(die.sprite != null && screen.bossIcon.sprite?.name == die.sprite.name,
            $"The defeat screen shows a die for tier {tier}, not {screen.bossIcon.sprite?.name}");
        var glow = screen.bossIcon.transform.parent.Find($"{BossEditorSection.EliteGlowName}{screen.bossIcon.name}");
        AssertEquals(glow != null && glow.gameObject.activeSelf, elite, $"The die's Elite glow for tier {tier}");
        var named = screen.GetComponentsInChildren<Il2CppTMPro.TMP_Text>()
            .Select(text => text.Shown()).Where(text => text.Contains(boss.ToString())).ToList();
        Assert(named.Count == 0, $"Nothing on the defeat screen names {boss}: {string.Join(" | ", named)}");
    }
}
