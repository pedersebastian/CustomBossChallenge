using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Visuals;
using CustomBossChallenge.Visuals.Models;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Bloons.Behaviors.Actions;
using Il2CppAssets.Scripts.Unity.Display;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;
using Num = System.Numerics;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A model of a boss's own (<see cref="BodyModels"/>) in place of every host's body: nothing of the host is seen, also when it is
/// damaged and beaten, and the display that the game keeps for the next boss has its body back: that one is played with the colours of
/// a boss's own (BodyModelsTest.Colours.cs), so one test sees to every host. (Diamondback can't be a host.)
/// </summary>
[FullSuiteOnly("every host")]
public partial class BodyModelsTest : CustomBossTest
{
    private static readonly BossType[] Hosts = Enum.GetValues<BossType>().Where(boss => boss != BossType.Diamondback).Take(6).ToArray();

    protected override IEnumerator Run()
    {
        try
        {
            yield return ToMainMenu();
            foreach (var host in Hosts) BodyModels.Give(host, false, Box());
            var bosses = Hosts.Select(host => host.ToString()).Concat(Enumerable.Repeat(Hosts[0].ToString(), 4));
            var options = new BossOptions {Boss = Hosts[0], Tiers = 10, TierBosses = string.Join(",", bosses)};
            yield return TierLookScene.Start(options, data => LoadIntoGame(data));
            for (var tier = 1; tier <= Hosts.Length; tier++) yield return CheckModel(options, tier);

            // Two at once have a model each
            yield return TierLookScene.Spawn(options, 1, _ => { });
            yield return TierLookScene.Spawn(options, 2, _ => { });
            yield return WaitFrames(20);
            CheckHidden("Two at once");
            AssertEquals(Models().Length, 2, "Two models");
            TierLookScene.RemoveBosses();
            yield return WaitForEachFrame(() => Models().Length == 0, "They go with their bosses", 5);

            yield return ToMainMenu();
            foreach (var host in Hosts) BodyModels.Give(host, false, null);
            // In the same session, with the displays the game has kept
            yield return PaintedMatch(options);
        }
        finally
        {
            foreach (var host in Hosts) BodyColours.Set(BossList.Name(host), false, null);
            foreach (var host in Hosts) BodyModels.Give(host, false, null);
        }
    }

    private IEnumerator CheckModel(BossOptions options, int tier)
    {
        var name = options.BossId(tier);
        Bloon? boss = null;
        yield return TierLookScene.Spawn(options, tier, spawned => boss = spawned);
        yield return WaitFrames(20);
        CheckHidden(name);
        AssertEquals(Models().Length, 1, $"{name} has its model");
        yield return Picture(name);

        HurtBy(boss!, 0.7f);
        yield return WaitFrames(30);
        CheckHidden(name + " damaged");
        yield return Picture(name + "-damaged");

        // A boss can't be hurt for some seconds after a skull
        InGame.instance.bridge.SetFastForward(true);
        yield return WaitFor(() =>
        {
            // The scene holds the boss still, so Phayze's dash, in which it can't be hurt, never gets to its end
            foreach (var behavior in boss!.bloonBehaviors.list)
            {
                if (behavior.TryCast<DashForwardsAction>() is {isDashing: true} dash) dash.endPos = 0;
            }

            if (boss.health > 0) Api.BossHits.HurtPastHelpers(boss, boss.bloonModel.maxHealth);
            return boss.health <= 0;
        }, $"{name} is beaten", 30);
        InGame.instance.bridge.SetFastForward(false);
        for (var i = 0; i < 4; i++)
        {
            yield return new WaitForSecondsRealtime(0.2f);
            CheckHidden($"{name} beaten {i}");
            yield return Picture($"{name}-beaten-{i}");
        }

        TierLookScene.RemoveBosses();
        yield return WaitForEachFrame(() => Models().Length == 0, $"The model of {name} goes with it", 5);
    }

    private static void HurtBy(Bloon boss, float share) => Hurt(boss, boss.health * share);

    private static IEnumerable<Renderer> All(UnityDisplayNode graphic) => graphic.GetComponentsInChildren<Renderer>(true);

    private static GameObject[] Models() => UnityEngine.Object.FindObjectsOfType<MeshFilter>().Where(part => part.name == "Box").Select(part => part.transform.root.gameObject).ToArray();

    private void CheckHidden(string name)
    {
        var seen = TierLookScene.Graphics().SelectMany(graphic => All(graphic).Where(renderer => renderer is {enabled: true, forceRenderingOff: false} && renderer.gameObject.activeInHierarchy)
            .Select(renderer => PathOf(renderer.transform, graphic.transform))).ToList();
        Log($"{name}: still drawn: {string.Join(", ", seen)}");
        var body = seen.Where(path => !path.Contains("Overlays") && !path.Contains(TierLookApplier.AuraName)).ToList();
        Assert(body.Count == 0, $"{name} is seen: {string.Join(", ", body)}");
    }

    private static string PathOf(Transform part, Transform root)
    {
        var path = part.name;
        for (var at = part.parent; at != null && at != root; at = at.parent) path = at.name + "/" + path;
        return path;
    }

    private static IEnumerator Picture(string name, string kind = "model")
    {
        if (ScreenshotTour.Folder is not {Length: > 0} folder) yield break;
        yield return TierLookScene.Crop(System.IO.Path.Combine(folder, $"{kind}-{name}.png"), TierLookScene.ScreenCenter(TierLookScene.Graphics()), Screen.height * 6 / 10);
    }

    /// <summary>A box twice as long as it is wide, in green</summary>
    private static GlbModel Box()
    {
        var piece = new List<(Num.Vector3 At, Num.Vector3 Out)>();
        var triangles = new List<int>();
        foreach (var way in new[] {Num.Vector3.UnitX, -Num.Vector3.UnitX, Num.Vector3.UnitY, -Num.Vector3.UnitY, Num.Vector3.UnitZ, -Num.Vector3.UnitZ})
        {
            var side = way.Y != 0 ? Num.Vector3.UnitZ : Num.Vector3.UnitY;
            var up = Num.Vector3.Cross(way, side);
            var start = piece.Count;
            foreach (var (a, b) in new[] {(-1, -1), (1, -1), (1, 1), (-1, 1)}) piece.Add(((way + side * a + up * b) * new Num.Vector3(0.5f, 0.4f, 1), way));
            triangles.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
        }

        var model = new GlbModel();
        model.Materials.Add(new GlbModel.Material("Green", new Num.Vector3(0.2f, 0.8f, 0.3f), 1, -1, false, false));
        var part = new GlbModel.Part {Name = "Box"};
        part.Pieces.Add(new GlbModel.Piece {Positions = piece.Select(corner => corner.At).ToArray(), Normals = piece.Select(corner => corner.Out).ToArray(), Triangles = triangles.ToArray(), Material = 0});
        model.Parts.Add(part);
        return model;
    }
}
