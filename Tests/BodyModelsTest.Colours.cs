using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Visuals;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Unity.Display;
using UnityEngine;

namespace CustomBossChallenge.Tests;

/// <summary>
/// The colours a boss mod gives its host's body (<see cref="BodyPainter"/>), on every host: the whole body has them, also when it is
/// damaged, and the display the game keeps for the next boss has its own back. Tier 6 has its glow on top.
/// </summary>
public partial class BodyModelsTest
{
    private IEnumerator PaintedMatch(BossOptions options)
    {
        foreach (var host in Hosts) BodyColours.Set(BossList.Name(host), false, ["#12062B", "#7A3CFF", "#F6E9FF"]);
        yield return TierLookScene.Start(options, data => LoadIntoGame(data));
        for (var tier = 1; tier <= Hosts.Length; tier++) yield return CheckColours(options, tier);

        // Two at once: the second leaves the first in its colours
        yield return TierLookScene.Spawn(options, 1, _ => { });
        yield return TierLookScene.Spawn(options, 2, _ => { });
        yield return WaitFrames(20);
        foreach (var graphic in TierLookScene.Graphics()) CheckPainted([graphic], "Two at once");
        AssertEquals(TierLookScene.Graphics().Count, 2, "Two bosses");
        yield return Picture("two", "body");
        TierLookScene.RemoveBosses();
        yield return WaitFrames(20);

        // A boss of the game that comes after gets the display of the painted one, in its own colours
        BodyColours.Set(BossList.Name(Hosts[0]), false, null);
        yield return TierLookScene.Spawn(options, 10, _ => { });
        yield return WaitFrames(20);
        Assert(TierLookScene.Graphics().SelectMany(Bodies).All(material => !BodyPainter.IsPainted(material)), "A boss without colours has its host's");
        yield return Picture("after", "body");
        yield return ToMainMenu();
        AssertEquals((BodyPainter.Count, BodyPainter.Held), (0, 0), "Nothing is kept after the match");
    }

    private IEnumerator CheckColours(BossOptions options, int tier)
    {
        var name = options.BossId(tier);
        Bloon? boss = null;
        yield return TierLookScene.Spawn(options, tier, spawned => boss = spawned);
        yield return WaitFrames(20);
        Assert(TierLookScene.Graphics().SelectMany(All).All(renderer => !renderer.forceRenderingOff), $"{name} has all of its own body back after the model");
        CheckPainted(TierLookScene.Graphics(), name);
        yield return Picture(name, "body");

        HurtBy(boss!, 0.7f);
        yield return WaitFrames(30);
        CheckPainted(TierLookScene.Graphics(), name + " damaged");
        yield return Picture(name + "-damaged", "body");
        TierLookScene.RemoveBosses();
        yield return WaitFrames(20);
    }

    private void CheckPainted(List<UnityDisplayNode> graphics, string name)
    {
        var bodies = graphics.SelectMany(Bodies).ToList();
        Log($"{name}: {bodies.Count} body materials: {string.Join(", ", bodies.Select(material => material.name).Distinct())}");
        Assert(bodies.Count > 0, $"{name} has a body");
        var plain = bodies.Where(material => !BodyPainter.IsPainted(material)).Select(material => material.name).ToList();
        Assert(plain.Count == 0, $"{name} isn't painted here: {string.Join(", ", plain)}");
        Assert(BodyPainter.Count > 0, $"{name} is painted");
    }

    private static IEnumerable<Material> Bodies(UnityDisplayNode graphic) => graphic.GetComponentsInChildren<Renderer>(true)
        .Where(renderer => renderer.TryCast<ParticleSystemRenderer>() == null && renderer.TryCast<SpriteRenderer>() == null)
        .SelectMany(renderer => renderer.sharedMaterials.ToArray()).Where(material => material != null && Hosts.Any(host => BodyPainter.IsOf(material, host)));
}
