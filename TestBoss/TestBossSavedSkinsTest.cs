using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// Bloons in the boss's skin that are on the map when a round is saved come back in the host's skin after a retry and in a
/// continued game (#522). The game dresses them again by the name of the match's boss, and it has no skin for a mod boss, so
/// it threw for each of them, and again when one was popped.
/// </summary>
public class TestBossSavedSkinsTest : BossModTest
{
    private static string? SkinOf(Bloon bloon) =>
        bloon.GetMutatorById(CbcApi.BossSkinMutator)?.mutator?.TryCast<AddBossSkinMutator>()?.bossName;

    private static List<string?> Skins() =>
        InGame.instance.GetBloons().ToArray().Where(bloon => !bloon.bloonModel.isBoss).Select(SkinOf).Where(skin => skin != null).ToList();

    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        var errors = new List<string>();
        void Logged(string section, string message)
        {
            if (message.Contains(nameof(TestBossFull))) errors.Add($"{section}: {message.Split('\n').First(line => line.Contains(nameof(TestBossFull)))}");
        }
        MelonLoader.MelonLogger.ErrorCallbackHandler += Logged;
        try
        {
            var boss = ModContent.GetInstance<TestBossFull>();
            TestBossFull.Forget();
            var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 5000};
            yield return StartBossGame(setup, dcm => dcm.disableMK = true);

            // The boss and what it sends stay on the map, so a round is saved with them on it
            var bridge = InGame.instance.bridge;
            foreach (var id in new[] {boss.ModelId(false, 1), "Green", "Ceramic"})
            {
                var model = bridge.Model.GetBloon(id);
                model.speed = 1;
                model.speedFrames = model.speed / 60f;
            }
            yield return WaitForTier(1);

            // Past its first skull, where the host sends bloons in its skin
            yield return WaitFor(() =>
            {
                if (Skins().Count > 0) return true;
                var onMap = BossOnMap;
                if (onMap == null || onMap.health < onMap.bloonModel.maxHealth * 0.6f) return false;
                onMap.Damage(onMap.bloonModel.maxHealth * 0.1f, null, false, false, false, null, Il2Cpp.BloonProperties.None,
                    Il2Cpp.BloonProperties.None, false, true, true, true, new Il2CppSystem.Nullable<int>());
                return false;
            }, "The boss sending bloons in its skin", 60);
            AssertEquals(string.Join(",", Skins().Distinct()), boss.Host.ToString(), "The skin the boss sends them in");

            var round = bridge.GetCurrentRound();
            yield return WaitFor(() =>
            {
                StartRound();
                return bridge.GetCurrentRound() >= round + 2 && HasSavedGame;
            }, "A round saved with the bloons on the map", 90);
            Log($"{Skins().Count} bloons in the skin on the map");

            yield return RetryLastRound();
            CheckSkins("a retry", boss, errors);
            yield return ContinueSavedGame();
            CheckSkins("a continued game", boss, errors);

            // Popping them makes new bloons, which take the skin over
            yield return PlayToVictory();
            AssertEquals(errors.Count, 0, $"Errors about the skin until the victory: {errors.FirstOrDefault()}");
            yield return ToMainMenu();
        }
        finally
        {
            MelonLoader.MelonLogger.ErrorCallbackHandler -= Logged;
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }

    private void CheckSkins(string when, ModCustomBoss boss, List<string> errors)
    {
        var skins = Skins();
        Log($"after {when}: {skins.Count} bloons in the skin of {string.Join(",", skins.Distinct())}, {errors.Count} errors");
        AssertEquals(errors.Count, 0, $"Errors about the skin after {when}: {errors.FirstOrDefault()}");
        Assert(skins.Count > 0, $"The bloons on the map came back in the skin after {when}");
        AssertEquals(string.Join(",", skins.Distinct()), boss.Host.ToString(), $"The skin after {when}");
    }
}
