using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Patches;
using Il2CppAssets.Scripts.Data.Boss;
using BTD_Mod_Helper.Extensions;
using Il2CppAssets.Scripts.Models.Bloons;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;
using Il2CppAssets.Scripts.Models.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Models.Towers;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Models.Towers.Filters;
using Il2CppAssets.Scripts.Unity;
using Il2CppAssets.Scripts.Unity.Achievements;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using Object = UnityEngine.Object;
using static CustomBossChallenge.Tests.TestUtils;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Extra tier models can be made for every boss, normal and elite
/// </summary>
public class ExtraTierModelTest : CustomBossTest
{
    /// <summary>
    /// What each of Bloonarius's spawn actions is called and how many bloons it spawns
    /// </summary>
    private static List<(string Id, int Count)> SpawnCounts(BloonModel boss) => boss.behaviors
        .Select(behaviour => behaviour.TryCast<SpawnBloonsActionModel>())
        .Where(spawn => spawn != null && spawn.bossName == "Bloonarius")
        .Select(spawn => (spawn!.actionId, spawn.spawnCount)).ToList();

    /// <summary>
    /// The numbers of a boss model's abilities that #467 makes stronger for tiers above 5, each turned so a bigger
    /// number is a stronger ability (a shorter interval counts as a bigger number)
    /// </summary>
    private static List<double> Strengths(BloonModel boss)
    {
        var strengths = new List<double>();
        foreach (var behaviour in boss.behaviors)
        {
            if (behaviour.Is<SpawnBloonsActionModel>(out var spawn)) { if (spawn.bossName is "Bloonarius" or "Diamondback") strengths.Add(spawn.spawnCount); }
            else if (behaviour.Is<StunTowersInRadiusActionModel>(out var stun)) strengths.AddRange([stun.stunDuration, stun.radius]);
            else if (behaviour.Is<FireballActionModel>(out var fireball)) strengths.Add(fireball.stunDuration);
            else if (behaviour.Is<AbilityCooldownZoneModel>(out var zone)) strengths.Add(-zone.multiplier);
            else if (behaviour.Is<SpawnBloonsUntilArmourBreaksActionModel>(out var rocks)) strengths.AddRange([rocks.initialSpawnPackSize, -rocks.timeBetweenSpawns]);
            else if (behaviour.Is<GenerateArmourActionModel>(out var armour)) strengths.Add(armour.amount);
            else if (behaviour.Is<DamageReductionModel>(out var reduction)) strengths.Add(reduction.amount);
            else if (behaviour.Is<GenerateShieldActionModel>(out var shield)) strengths.Add(shield.amount);
            else if (behaviour.Is<PhayzeBehaviorModel>(out var phayze)) strengths.Add(phayze.shieldSpeedBoost);
            else if (behaviour.Is<LychBossSuperScriptModel>(out var lych))
            {
                strengths.AddRange([lych.tombstoneHealthOverride, lych.tombstoneBfbHealthOverride, lych.tombstoneMoabHealthOverride,
                    lych.tombstoneZomgHealthOverride, -lych.tombstoneInterval, lych.tombstoneSpawnSpeedModifier]);
            }
        }

        return strengths;
    }

    protected override IEnumerator Run()
    {
        foreach (var boss in Enum.GetValues<BossType>())
        {
            foreach (var elite in new[] {false, true})
            {
                var options = new BossOptions {Boss = boss, Elite = elite, Tiers = 10};
                var tier5 = AssertNotNull(Game.instance.model.GetBloon(options.BossId(5)), $"No {options.BossId(5)}");
                var skulls = SkullModifier.GetSkulls(tier5);
                var before = SpawnCounts(tier5);
                var tier5Strengths = Strengths(tier5);
                var previousStrengths = tier5Strengths;
                Assert(tier5Strengths.Count > 0, $"{tier5.id} has abilities that grow on extra tiers");

                for (var tier = 6; tier <= 10; tier++)
                {
                    var model = ExtraTiers.CreateTier(tier5, options, tier);
                    AssertEquals(model.id, options.BossId(tier), "Extra tier id");
                    AssertEquals(model.name, options.BossId(tier), "Extra tier name");
                    Assert(model.isBoss && !model.isBossSegment, $"{model.id} must be a boss");
                    AssertEquals(model.baseId, tier5.baseId, $"{model.id} base id");
                    AssertEquals(model.maxHealth,
                        TierMath.ScaleHealth(tier5.maxHealth, Math.Pow(1.5, tier - 5)), $"{model.id} health");
                    AssertEquals(model.speed, tier5.speed, $"{model.id} speed");
                    Assert(SameValues(SkullModifier.GetSkulls(model), skulls), $"{model.id} skulls");

                    // #467: every boss's abilities are stronger than the tier before's (never weaker), and the shared
                    // tier 5 model keeps its own
                    var strengths = Strengths(model);
                    AssertEquals(strengths.Count, tier5Strengths.Count, $"{model.id} abilities");
                    Assert(strengths.Zip(previousStrengths).All(pair => pair.First >= pair.Second - 1e-6),
                        $"{model.id} abilities must not be weaker than tier {tier - 1}'s");
                    Assert(strengths.Zip(tier5Strengths).Any(pair => pair.First > pair.Second + 1e-6),
                        $"{model.id} abilities must be stronger than tier 5's");
                    Assert(Strengths(tier5).SequenceEqual(tier5Strengths), $"{tier5.id} must stay untouched by {model.id}");
                    previousStrengths = strengths;

                    // Bloonarius's spawns grow by exact numbers
                    if (boss != BossType.Bloonarius) continue;
                    var after = SpawnCounts(model);
                    AssertEquals(after.Count, before.Count, $"{model.id} spawn actions");
                    for (var i = 0; i < before.Count; i++)
                    {
                        var expected = before[i].Id == "StrongSpawn"
                            ? TierMath.StrongSpawnCount(before[i].Count, tier)
                            : TierMath.WeakSpawnCount(before[i].Count, tier);
                        AssertEquals(after[i].Count, expected, $"{model.id} {before[i].Id} count");
                        Assert(after[i].Count > before[i].Count, $"{model.id} {before[i].Id} must grow");
                    }

                    Assert(SpawnCounts(tier5).SequenceEqual(before), "The tier 5 model's spawns must stay untouched");
                }

                AssertEquals(tier5.id, options.BossId(5), "The tier 5 model must stay untouched");
            }
        }

        Assert(!Game.instance.model.DoesBloonExist("Bloonarius6"), "Extra tiers must not leak into the base game model");

        // Every boss the mod offers must be playable, and a boss without models (like after a game update renamed
        // them) is handled without errors
        foreach (var boss in Enum.GetValues<BossType>())
        {
            AssertEquals(ExtraTiers.MissingVanillaTier(Game.instance.model, new BossOptions {Boss = boss, Tiers = 10}),
                null, $"{boss} is missing a tier");
        }

        var gone = new BossOptions {Boss = (BossType) 99, Tiers = 7};
        AssertEquals(ExtraTiers.MissingVanillaTier(Game.instance.model, gone), gone.BossId(1), "Missing boss");
        AssertEquals(ExtraTiers.AvailableTiers(Game.instance.model, gone), 0, "Tiers of a missing boss");
        AssertEquals(ExtraTiers.Add(Game.instance.model, gone), 0, "Extra tiers of a missing boss");
        AssertEquals(ExtraTiers.AvailableTiers(Game.instance.model, new BossOptions {Tiers = 7}), 5,
            "Only the vanilla tiers exist outside a match");
        yield break;
    }
}

/// <summary>
/// Plays real custom games with a strong tower: the boss spawns on its own on the chosen rounds, and the game is
/// won exactly when the last chosen tier is defeated - both with more and with fewer tiers than vanilla
/// </summary>
[FullSuiteOnly("plays games with extra tiers to victory")]
public class ExtraTierGameTest : CustomBossTest
{
    public const float TimeoutSeconds = 240;

    protected override IEnumerator Run()
    {
        var achievements = Achievements();
        yield return PlayToVictory(new BossOptions {Tiers = 6, SpeedPerTier = 20, HealthPerTier = 30, SpawnRounds = "40,41,42,43,44,45"});

        // Winning a custom game counts towards no achievement, not even when progress is set directly
        Assert(AchievementPatches.Blocked, "Achievements must be blocked in a custom game");
        var manager = AssertNotNull(Object.FindObjectOfType<AchievementManager>(), "No achievement manager")!;
        var open = manager.GetAchievements().ToArray().First(achievement => !achievement.WasAchieved);
        manager.IncreaseAchievementProgress(open.Id, 1);
        yield return new WaitForSecondsRealtime(3);
        var changed = Achievements().Where(pair => achievements.TryGetValue(pair.Key, out var before) && before != pair.Value)
            .Select(pair => $"{pair.Key} {achievements[pair.Key]} -> {pair.Value}").ToList();

        yield return ToMainMenu();
        Assert(!AchievementPatches.Blocked, "Achievements must count again after leaving the custom game");
        // Undo a leaked increase on the player's profile before failing
        if (changed.Count > 0) manager.SetAchievementProgress(open.Id, achievements[open.Id].Progress);
        AssertEquals(string.Join(", ", changed), "", "Achievements changed in a custom game");
        // On easy a normal game ends at round 40, which used to end boss games after the first tier
        yield return PlayToVictory(new BossOptions {Tiers = 2, SpawnRounds = "40,41"}, "Easy");
        yield return ToMainMenu();
    }

    private static Dictionary<int, (float Progress, bool Achieved)> Achievements() =>
        Object.FindObjectOfType<AchievementManager>().GetAchievements().ToArray()
            .ToDictionary(achievement => achievement.Id, achievement => (achievement.CurrentProgress, achievement.WasAchieved));

    private IEnumerator PlayToVictory(BossOptions options, string difficulty = "Medium")
    {
        var dcm = BaseDcm();
        dcm.difficulty = difficulty;
        dcm.startRules.round = 39;
        dcm.startRules.lives = dcm.startRules.maxLives = 5000;
        dcm.bloonModifiers.healthMultipliers.boss = 0.1f;
        dcm.disableMK = true;
        var data = SetupBossChallenge(CustomBossState.Prepare(dcm, options), options.Boss);
        yield return LoadIntoGame(data);

        var gameModel = InGame.instance.GetGameModel();
        Assert(ExtraTiers.HasAllTiers(gameModel, options), "The match is missing boss tier models");
        AssertScaledTiers(gameModel, options);

        var bossManager = InGame.instance.bridge.Simulation.map.spawner.bossBloonManager;
        AssertEquals(TierMath.FormatRounds(bossManager.spawnRounds), TierMath.FormatRounds(options.GameSpawnRounds),
            "Spawn rounds in the match");

        PlaceStrongTower(gameModel.GetTowerFromId("DartMonkey"));
        InGame.instance.bridge.SetFastForward(true);

        var highestTier = 0;
        var start = Time.realtimeSinceStartup;
        while (!InGame.instance.bridge.Simulation.gameWon)
        {
            if (InGame.instance.bridge.Simulation.GameOver) Fail($"The game was lost on round {InGame.instance.bridge.GetCurrentRound() + 1}");
            if (Time.realtimeSinceStartup - start > TimeoutSeconds)
            {
                Fail($"No victory after {TimeoutSeconds}s; highest tier {highestTier}, " +
                     $"round {InGame.instance.bridge.GetCurrentRound()}");
            }

            // The tier counter moves on once the last boss is defeated, so only count tiers that have a boss
            if (bossManager.CurrentBossTier > highestTier && bossManager.CurrentBoss != null)
            {
                highestTier = bossManager.CurrentBossTier;
                AssertEquals(bossManager.CurrentBoss.bloonModel.id, options.BossId(highestTier), "Spawned boss");
                Log($"tier {highestTier} spawned on round {InGame.instance.bridge.GetCurrentRound() + 1}");
                AssertEquals(InGame.instance.bridge.GetCurrentRound() + 1, options.EffectiveSpawnRounds[highestTier - 1],
                    $"Round tier {highestTier} spawned on");
            }

            if (!InGame.instance.bridge.AreRoundsActive()) InGame.instance.bridge.StartRound();
            yield return new WaitForSecondsRealtime(0.25f);
        }

        AssertEquals(highestTier, options.Tiers, "Victory must come with the last chosen tier");
        Log($"won after tier {highestTier}");
    }

    /// <summary>
    /// Makes the match's dart monkey pop everything on screen, including bosses
    /// </summary>
    internal static void PlaceStrongTower(TowerModel towerModel)
    {
        MakeStrong(towerModel);
        CreateTowerAt(InGame.instance.bridge, Vector2.zero, towerModel, costOverride: 0);
    }

    /// <summary>
    /// Changes the match's tower model so its towers pop everything on screen, including bosses
    /// </summary>
    internal static void MakeStrong(TowerModel towerModel)
    {
        foreach (var attack in towerModel.GetAttackModels())
        {
            attack.range = 2000;
            foreach (var weapon in attack.weapons)
            {
                weapon.rate = 0.02f;
                weapon.projectile.pierce = 100000;
                var damage = weapon.projectile.GetDamageModel();
                if (damage == null) continue;
                damage.damage = 1000000;
                damage.immuneBloonProperties = Il2Cpp.BloonProperties.None;
            }
        }

        towerModel.range = 2000;
        towerModel.GetDescendants<FilterInvisibleModel>().ForEach(filter => filter.isActive = false);
    }
}

/// <summary>
/// Speed and Health per Tier give every tier of every boss, normal and Elite, the values the formulas promise, and
/// never touch the game's own models
/// </summary>
public class TierScalingTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        var game = Game.instance.model;
        foreach (var boss in Enum.GetValues<BossType>())
        {
            foreach (var elite in new[] {false, true})
            {
                foreach (var (speed, health) in new[] {(0, 0), (20, 50), (-10, -10), (50, 200)})
                {
                    var options = new BossOptions
                        {Boss = boss, Elite = elite, Tiers = 10, SpeedPerTier = speed, HealthPerTier = health};
                    var tier5 = game.GetBloon(options.BossId(5));
                    for (var tier = 1; tier <= 10; tier++)
                    {
                        var source = tier <= 5 ? game.GetBloon(options.BossId(tier)) : tier5;
                        var gameSpeed = source.speed;
                        var gameHealth = source.maxHealth;
                        var model = tier <= 5 ? source.Clone().Cast<Il2CppAssets.Scripts.Models.Bloons.BloonModel>()
                            : ExtraTiers.CreateTier(tier5, options, tier);
                        TierScaling.Scale(model, TierScaling.Values.Of(source), options, tier);

                        var factor = (float) TierMath.SpeedFactor(tier, speed);
                        Assert(Math.Abs(model.speed - gameSpeed * factor) < 0.0001f, $"{options.BossId(tier)} speed at {speed} %");
                        AssertEquals(model.maxHealth, TierMath.ScaleHealth(gameHealth,
                            TierMath.ExtraTierFactor(tier) * TierMath.HealthFactor(tier, health)), $"{options.BossId(tier)} health at {health} %");
                        AssertEquals(source.speed, gameSpeed, $"The game's {source.id} speed must stay untouched");
                        AssertEquals(source.maxHealth, gameHealth, $"The game's {source.id} health must stay untouched");
                    }
                }
            }
        }

        // Faster later tiers are faster than the tier before them, whatever the game's own steps are
        var fast = new BossOptions {Boss = BossType.Phayze, SpeedPerTier = 25};
        var tier1 = game.GetBloon(fast.BossId(1)).Clone().Cast<Il2CppAssets.Scripts.Models.Bloons.BloonModel>();
        var tier2 = game.GetBloon(fast.BossId(2)).Clone().Cast<Il2CppAssets.Scripts.Models.Bloons.BloonModel>();
        TierScaling.Scale(tier1, TierScaling.Values.Of(game.GetBloon(fast.BossId(1))), fast, 1);
        TierScaling.Scale(tier2, TierScaling.Values.Of(game.GetBloon(fast.BossId(2))), fast, 2);
        Assert(tier2.speed > tier1.speed, $"Phayze tier 2 ({tier2.speed}) must be faster than tier 1 ({tier1.speed})");
        yield break;
    }
}

/// <summary>
/// In a real game, Bloonarius's strongest attack spawns the BADs the tier promises (#467): tier 6 and 10 spawn
/// <see cref="TierMath.StrongSpawnCount"/> times as many as tier 5. The boss is pushed past its skulls like in
/// <see cref="SkullBehaviourTest"/>, and the BADs are counted (each one once, however long it lives) until no more
/// come. How many skulls spawn BADs is read from tier 5, so the test holds whichever skull has the attack.
/// </summary>
[FullSuiteOnly("pushes Bloonarius tiers 5, 6 and 10 through their skulls")]
public class ExtraTierAbilityGameTest : CustomBossTest
{
    /// <summary>
    /// The longest a skull may take to come after the boss's health was pushed past it
    /// </summary>
    private const float SkullTimeout = 20;

    /// <summary>
    /// How long no new BAD may show before the skull's spawns count as done; longer than the boss's attack animation
    /// and the time between two BADs
    /// </summary>
    private const float QuietSeconds = 4;

    protected override IEnumerator Run()
    {
        var options = new BossOptions {Boss = BossType.Bloonarius, Tiers = 10};
        yield return TierLookScene.Start(options, data => LoadIntoGame(data));

        var seen = new Dictionary<int, int>();
        foreach (var tier in new[] {5, 6, 10})
        {
            Bloon? boss = null;
            yield return TierLookScene.Spawn(options, tier, spawned => boss = spawned);
            var skulls = SkullModifier.GetSkulls(InGame.instance.bridge.Model.GetBloon(options.BossId(tier)))!
                .OrderByDescending(percent => percent).ToArray();

            var bads = new HashSet<int>();
            for (var skull = 0; skull < skulls.Length; skull++)
            {
                // Push the health just past the skull; the game holds it there for the skull's attack
                var target = skulls[skull] - 0.002f;
                var damage = boss!.health - target * boss.bloonModel.maxHealth;
                if (damage > 0)
                {
                    boss.ClearArmour();
                    boss.Damage(damage, null, false, false, false, null, Il2Cpp.BloonProperties.None,
                        Il2Cpp.BloonProperties.None, false, true, true, true, new Il2CppSystem.Nullable<int>());
                }

                var start = Time.realtimeSinceStartup;
                while (InGame.instance.bridge.GetCurrentBossSkull() <= skull)
                {
                    if (Time.realtimeSinceStartup - start > SkullTimeout) Fail($"Bloonarius tier {tier} never reached skull {skull + 1}");
                    CountBads(bads);
                    yield return new WaitForSecondsRealtime(0.1f);
                }

                // Count until no BAD has shown for a while, then clear the skull's bloons so the next one is alone
                var lastNew = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - lastNew < QuietSeconds)
                {
                    if (CountBads(bads)) lastNew = Time.realtimeSinceStartup;
                    yield return new WaitForSecondsRealtime(0.1f);
                }

                foreach (var bloon in InGame.instance.GetBloons().ToArray())
                {
                    if (!bloon.bloonModel.isBoss && !bloon.bloonModel.isBossSegment) bloon.Destroy();
                }
            }

            seen[tier] = bads.Count;
            Log($"Bloonarius tier {tier}: {bads.Count} BADs");
            TierLookScene.RemoveBosses();
            yield return new WaitForSecondsRealtime(0.25f);
        }

        Assert(seen[5] >= 1, "Bloonarius tier 5 spawned no BADs");
        foreach (var tier in new[] {6, 10})
        {
            AssertEquals(seen[tier], seen[5] * TierMath.StrongSpawnCount(1, tier), $"BADs spawned by Bloonarius tier {tier}");
        }

        yield return ToMainMenu();
    }

    /// <summary>
    /// Adds the BADs in the game that weren't counted yet
    /// </summary>
    /// <returns>Whether there was a new one</returns>
    private static bool CountBads(HashSet<int> bads)
    {
        var added = false;
        foreach (var bloon in InGame.instance.GetBloons().ToArray())
        {
            if (bloon.bloonModel.id.StartsWith("Bad") && bads.Add(bloon.Id.Id)) added = true;
        }

        return added;
    }
}
