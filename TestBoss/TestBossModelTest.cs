using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api.Commands;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;
using CustomBossChallenge.Commands;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary><c>BodyModel</c>: the test boss with a model from Blender, from the moment it comes until its end has been played</summary>
public class TestBossModelTest : ToolkitTestBase
{
    protected override bool ExpectsHookFailures => true;

    private const string File = "body.glb";

    protected override IEnumerator RunWithBoss()
    {
        TestBossFull.Model = "nobody.glb";
        yield return OpenBossCreator();
        yield return ToMainMenu();
        Assert(Tell(false).Contains("nobody.glb isn't in the mod"), "A file that isn't there is told about");
        TestBossFull.Model = File;
        yield return OpenBossCreator();
        yield return ToMainMenu();
        var told = Tell(true);
        Assert(told.Contains("WingL") && told.Contains("Idle (1.0 s)") && told.Contains("Death (2.0 s)"), $"The command tells what it has: {told}");

        yield return StartMatch(beforeStart: () => TestBossFull.Model = File, tiers: 7);
        AssertShown("on the map");
        AssertEquals((AnimationLooping(Boss), AnimationPlaying(Boss)), ("Idle", (string?) null), "It has arrived and is idle");
        var wing = Part("WingL");
        var turned = wing.localRotation;
        yield return WaitFrames(15);
        Assert(Quaternion.Angle(turned, wing.localRotation) > 1, "Its wings go");
        yield return PanelTestPictures.Picture("model-idle");

        // The hooks
        var (played, looped, wrong, hidden) = (false, false, true, false);
        yield return InHook(context =>
        {
            played = context.PlayAnimation("hit");
            looped = context.LoopAnimation("Rage");
            wrong = context.PlayAnimation("Dance") || context.LoopAnimation("Dance") || context.ShowBodyPart("Tail2", false);
            hidden = context.ShowBodyPart("Shell", false);
        });
        AssertEquals((played, looped, wrong, hidden), (true, true, false, true), "What the hooks answer");
        AssertEquals((AnimationLooping(Boss), AnimationPlaying(Boss)), ("Rage", "Hit"), "What the hooks asked for");
        yield return DrawFrames();
        Assert(!Part("Shell").gameObject.activeInHierarchy && Part("Tail").gameObject.activeInHierarchy, "The shell is off");
        yield return WaitFrames(60);
        AssertEquals(AnimationPlaying(Boss), null, "It is over");
        yield return PanelTestPictures.Picture("model-no-shell");

        // A skull, and a game that is loaded with the boss on the map
        yield return GoToSkull(1);
        yield return WaitFor(() => AnimationPlaying(Boss) == "Skull", "It turns at a skull", 3);
        AssertEquals(string.Join(", ", AnimationsStarted(Boss)), "Spawn, Hit, Skull", "What it has played");
        yield return RetryLastRound();
        yield return WaitForTier(1);
        yield return WaitFor(() => ModelOnMap(Boss) != null, "It is there after a retry", 10);
        yield return WaitFor(() => AnimationPlaying(Boss) == null, "It has arrived", 10);
        AssertShown("after a retry");
        AssertEquals(AnimationsStarted(Boss).Last(), "Spawn", "It arrived again");
        yield return WaitFrames(200);

        // Its end is played after the game has taken the boss away
        var root = ModelOnMap(Boss)!;
        yield return BeatBoss();
        yield return DrawFrames();
        Assert(root != null && AnimationPlaying(Boss) == "Death", $"Its end is played: {AnimationPlaying(Boss)}");
        yield return WaitFrames(20);
        yield return PanelTestPictures.Picture("model-death");
        yield return WaitFrames(150);
        Assert(ModelOnMap(Boss) == null, "And then it is gone");

        // The next tier has the same display from the game, and all of its parts
        yield return SpawnTier(2);
        yield return WaitForEachFrame(() => ModelOnMap(Boss) != null, "Tier 2 has it too", 10);
        AssertEquals(AnimationPlaying(Boss), "Spawn", "It arrives");
        yield return WaitFor(() => AnimationPlaying(Boss) == null, "It has arrived", 10);
        AssertShown("in tier 2");
        Assert(Part("Shell").gameObject.activeInHierarchy, "The shell is back");

        var line = LineOf(Part("Tail"));
        var across = ModelOnMap(Boss)!.transform.lossyScale.x;

        // Tier 7 has its colour on the line, the light round it, and is a little bigger
        yield return BeatBoss();
        yield return WaitFrames(150);
        yield return SpawnTier(7);
        yield return WaitFor(() => ModelOnMap(Boss) != null && AnimationPlaying(Boss) == null, "Tier 7 has arrived", 10);
        AssertShown("in tier 7");
        yield return new WaitForSecondsRealtime(0.5f);
        var there = LineOf(Part("Tail"));
        yield return PanelTestPictures.Picture("model-tier7");
        Assert(line.maxColorComponent < 0.2f && there is {b: > 0.8f, r: < 0.2f}, $"The line is in the tier's colour: {line.ToString()}, then {there.ToString()}");
        AssertNear(ModelOnMap(Boss)!.transform.lossyScale.x / across, 1.06f, 0.001f, "Its size next to tier 2's");
        Assert(There.GetUnityDisplayNode().GetComponentsInChildren<Renderer>(false).Any(renderer => renderer.name == Aura && !renderer.forceRenderingOff), "The light round it");
        yield return PanelTestPictures.Picture("model-tier7");

        // A file from the disk: not in a match, but after one
        using var glb = Boss.OpenEmbedded(File)!;
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CustomBossChallenge test body.glb");
        using (var copy = System.IO.File.Create(path)) glb.CopyTo(copy);
        Assert(Tell(false, path).Contains("go to the main menu"), "Not in a match");
        yield return ToMainMenu();
        AssertEquals(FindObject(), null, "Nothing is left of it after the match");
        TestBossFull.Model = null;
        try
        {
            Assert(Tell(false, path + "x").Contains("no file"), "No such file");
            Assert(Tell(true, path, true).Contains("WingL"), "The Elite boss gets the file");
        }
        finally
        {
            System.IO.File.Delete(path);
        }

        yield return StartBossGame(new BossTestSetup(Boss.Boss) {Elite = true, Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 50000, BossHealth = 10, BossSpeed = 0.5f},
            dcm => dcm.disableMK = true);
        yield return SpawnTier(1);
        yield return WaitFor(() => ModelOnMap(Boss) != null && AnimationPlaying(Boss) == null, "The Elite boss has the file's model", 10);
        AssertNear(ModelOnMap(Boss)!.transform.lossyScale.x / across, 80 / 60f, 0.001f, "Its size next to the normal boss's");
        yield return PanelTestPictures.Picture("model-elite");

        // Neither has one now: the host's body is seen
        yield return ToMainMenu();
        Assert(Tell(true, null, true, true).Contains("has no BodyModel"), "The Elite boss has none again");
        Assert(Tell(true).Contains("has no BodyModel"), "It has none now");
        yield return StartMatch();
        AssertEquals(ModelOnMap(Boss), null, "No model");
        Assert(Seen(There.GetUnityDisplayNode().gameObject).Length > 0, "The host's body is seen again");
    }

    private const string Aura = "CustomBossTierAura";

    private static GameObject? FindObject() => GameObject.Find("CustomBossBody") is { } there && there != null ? there : null;

    /// <summary>The colour of the line round a part: the material CBC calls that, and what the tier puts over it</summary>
    private static Color LineOf(Transform part)
    {
        var renderer = part.GetComponent<MeshRenderer>();
        var at = renderer.sharedMaterials.ToList().FindIndex(material => material.name.EndsWith(" line"));
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block, at);
        // The block of one material says that it is empty also when it isn't
        return block.HasColor("_BaseColor") ? block.GetColor("_BaseColor") : renderer.sharedMaterials[at].GetColor("_BaseColor");
    }

    private string Tell(bool works, string? file = null, bool elite = false, bool reset = false)
    {
        var command = GetContent<BossModelCommand>().Single();
        (command.Boss, command.File, command.Elite, command.Reset) = ("TestBossFull", file, elite, reset);
        var said = "";
        AssertEquals(command.Execute(ref said), works, $"boss model: {said}");
        return said;
    }

    private Transform Part(string name) => AssertNotNull(ModelOnMap(Boss), "The model is on the map")!.GetComponentsInChildren<Transform>(true).First(part => part.name == name);

    private void AssertShown(string when)
    {
        var root = AssertNotNull(ModelOnMap(Boss), $"The model is on the map {when}")!;
        var body = There.GetUnityDisplayNode();
        Assert(Vector3.Distance(root.transform.position, body.transform.position) < 3, $"It is where the boss is {when}");
        AssertEquals(string.Join(", ", Seen(body.gameObject)), "", $"Nothing of the host is seen {when}");
        var bounds = root.GetComponentsInChildren<Renderer>(false).Select(renderer => renderer.bounds).Aggregate((all, one) =>
        {
            all.Encapsulate(one);
            return all;
        });
        Assert(Mathf.Max(bounds.size.x, bounds.size.z) is > 40 and < 90, $"It is as big as it asked for {when}: {bounds.size.ToString()}");
    }

    /// <summary>What is drawn of the host's body: not the light CBC puts round tiers 6 to 10, which comes a moment after the boss</summary>
    private static string[] Seen(GameObject body) => body.GetComponentsInChildren<Renderer>(false)
        .Where(renderer => renderer.enabled && !renderer.forceRenderingOff && renderer.name != Aura && !UnderOverlays(renderer.transform)).Select(renderer => renderer.name).ToArray();

    private static bool UnderOverlays(Transform part)
    {
        for (var at = part; at != null; at = at.parent)
        {
            if (at.name.EndsWith("Overlays")) return true;
        }

        return false;
    }
}
