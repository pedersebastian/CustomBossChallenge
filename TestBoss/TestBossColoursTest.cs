using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.InGame.Races;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomBossChallenge.TestBoss;

/// <summary><c>BodyColours</c>: the test boss is made from Bloonarius and looks it nowhere</summary>
public class TestBossColoursTest : ToolkitTestBase
{
    protected override IEnumerator RunWithBoss()
    {
        yield return OpenBossCreator();
        Assert(PickBossInCreator(Boss), "The boss is picked");
        yield return new WaitForSecondsRealtime(1);
        yield return PanelTestPictures.Picture("colours-creator");
        yield return ToMainMenu();

        yield return StartMatch();
        yield return DrawFrames();
        var icon = Object.FindObjectOfType<BossUI>().bossImg.sprite;
        Assert(icon != null && icon.texture.name.Contains("Painted"), $"The icon by the health bar: {icon?.texture.name}");
        AssertPainted("on the map");
        yield return PanelTestPictures.Picture("colours-match");
        yield return RetryLastRound();
        yield return WaitForTier(1);
        // As it is drawn, from the first frame it is seen in: earlier in a frame the game still has the last boss's display out
        for (var frame = 0; frame == 0 || frame < 1200 && Bodies().Length == 0; frame++) yield return new WaitForEndOfFrame();
        AssertPainted("after a retry");
    }

    private void AssertPainted(string when)
    {
        var bodies = Bodies();
        Assert(bodies.Length > 0 && bodies.All(name => name.EndsWith(" painted")), $"Its body is painted {when}: {string.Join(", ", bodies)}");
    }

    /// <summary>The textures of what is seen of the body</summary>
    private string[] Bodies() => There.GetUnityDisplayNode() is not { } body || body == null ? [] : body.GetComponentsInChildren<SkinnedMeshRenderer>(false)
        .Where(renderer => renderer.enabled && renderer.sharedMaterial.HasProperty("_MainTex") && renderer.sharedMaterial.mainTexture != null)
        .Select(renderer => renderer.sharedMaterial.mainTexture.name).Distinct().OrderBy(name => name).ToArray();
}
