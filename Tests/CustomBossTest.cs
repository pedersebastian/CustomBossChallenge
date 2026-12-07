using System;
using System.Collections;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// Base for CBC's own tests: <see cref="BossModTest"/>, with what only CBC's tests need
/// </summary>
public abstract class CustomBossTest : BossModTest
{
    /// <summary>
    /// Every tier in <paramref name="match"/> has the speed and health Speed and Health per Tier give it, worked out
    /// from the values the match's models had before they were scaled
    /// </summary>
    protected void AssertScaledTiers(Il2CppAssets.Scripts.Models.GameModel match, Config.BossOptions options)
    {
        for (var tier = 1; tier <= options.Tiers; tier++)
        {
            var model = match.GetBloon(options.BossId(tier));
            var source = Config.TierScaling.Original(match, options.SourceId(tier));
            // In Advanced Mode each tier has its own speed and health on top
            var speed = (float) (Config.TierMath.SpeedFactor(tier, options.SpeedPerTier) * options.TierSpeedFactor(tier));
            Assert(Math.Abs(model.speed - source.Speed * speed) < 0.0001f,
                $"{model.id} speed {model.speed}, expected {source.Speed * speed}");
            Assert(Math.Abs(model.speedFrames - source.SpeedFrames * speed) < 0.0001f, $"{model.id} speed frames");
            // The game applies Boss Health to the models after they are scaled, so compare health with tier 1's
            var expected = Config.TierMath.ScaleHealth(source.MaxHealth,
                Config.TierMath.ExtraTierFactor(tier) * Config.TierMath.HealthFactor(tier, options.HealthPerTier) *
                options.TierHealthFactor(tier)) /
                (double) Config.TierMath.ScaleHealth(Config.TierScaling.Original(match, options.BossId(1)).MaxHealth,
                    options.TierHealthFactor(1));
            var actual = model.maxHealth / (double) match.GetBloon(options.BossId(1)).maxHealth;
            Assert(Math.Abs(actual / expected - 1) < 0.001, $"{model.id} health is x{actual} of tier 1, expected x{expected}");
        }

        // Compared with the game's own models, each tier is faster than tier 1 by exactly Speed per Tier
        var game = Il2CppAssets.Scripts.Unity.Game.instance.model;
        var tier1 = match.GetBloon(options.BossId(1)).speed / game.GetBloon(options.BossId(1)).speed;
        for (var tier = 2; tier <= Math.Min(options.Tiers, Config.TierMath.VanillaTiers); tier++)
        {
            var ratio = match.GetBloon(options.BossId(tier)).speed / game.GetBloon(options.BossId(tier)).speed / tier1;
            var own = options.TierSpeedFactor(tier) / options.TierSpeedFactor(1);
            Assert(Math.Abs(ratio - Config.TierMath.SpeedFactor(tier, options.SpeedPerTier) * own) < 0.001,
                $"Tier {tier} is x{ratio} as fast as the game makes it, compared with tier 1");
        }
    }

    /// <summary>
    /// Plays rounds until the game is lost, then waits for the defeat screen
    /// </summary>
    protected IEnumerator LoseAndOpenDefeatScreen(Action<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen> found)
    {
        var bridge = InGame.instance.bridge;
        bridge.SetFastForward(true);
        var start = Time.realtimeSinceStartup;
        while (!bridge.Simulation.GameOver)
        {
            if (Time.realtimeSinceStartup - start > BossNotDefeatedTest.TimeoutSeconds) Fail("The game didn't end");
            if (!bridge.AreRoundsActive()) bridge.StartRound();
            yield return new WaitForSecondsRealtime(0.25f);
        }
        Log($"lost on round {bridge.GetCurrentRound() + 1}");

        Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen? screen;
        start = Time.realtimeSinceStartup;
        while ((screen = UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen>()) == null)
        {
            if (Time.realtimeSinceStartup - start > 30) Fail("The defeat screen did not open");
            yield return new WaitForSecondsRealtime(0.25f);
        }
        yield return new WaitForSecondsRealtime(1);
        found(screen);
    }

    /// <summary>
    /// Waits for the game to go on after a retry from the defeat screen
    /// </summary>
    protected IEnumerator WaitForResume()
    {
        var start = Time.realtimeSinceStartup;
        while (InGame.instance?.bridge?.Simulation == null || InGame.instance.bridge.Simulation.GameOver ||
               UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen>() != null)
        {
            if (Time.realtimeSinceStartup - start > 30)
            {
                var screen = UnityEngine.Object.FindObjectOfType<Il2CppAssets.Scripts.Unity.UI_New.GameOver.BossDefeatScreen>();
                Fail($"The game did not resume after the retry: game over {InGame.instance?.bridge?.Simulation?.GameOver}, " +
                     $"defeat screen {(screen == null ? "closed" : $"open, active {screen.gameObject.activeInHierarchy}")}");
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }
        yield return new WaitForSecondsRealtime(1);
    }
}
