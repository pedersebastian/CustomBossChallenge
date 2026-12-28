using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api.Enums;
using BTD_Mod_Helper.Extensions;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The marks a boss puts on towers: where they are drawn, their time, the tower's paint, which is as it was afterwards, and that they go
/// with the time, the tower, the boss and the match
/// </summary>
public class TestBossMarksTest : ToolkitTestBase
{
    private static readonly Color Ice = new(0.35f, 0.8f, 1), Gold = new(1, 0.78f, 0.15f);

    protected override IEnumerator RunWithBoss()
    {
        // The towers must not take it to a skull: the test boss freezes them there
        yield return StartMatch(1000, tiers: 2);
        ClearBloons();
        var (dart, ninja, tack, tall) = (PlaceTower("DartMonkey", -60, 20), PlaceTower("NinjaMonkey-030", -20, 20), PlaceTower("TackShooter-200", 30, 20),
            PlaceTower("SuperMonkey-400", 75, 20));
        yield return WaitFor(() => new[] {dart, ninja, tack, tall}.All(tower => tower.GetUnityDisplayNode() is { } node && node.GetComponentsInChildren<Renderer>().Length > 0),
            "The towers are drawn", 10);
        yield return DrawFrames(10);
        var (plain, plainNinja, plainTall) = (OutlineOf(dart), OutlineOf(ninja), OutlineOf(tall));

        yield return InHook(c =>
        {
            Assert(c.MarkTower(dart, VanillaSprites.IceMonkeyIcon, 2, Ice) && c.MarkTower(ninja, VanillaSprites.LockIcon, float.PositiveInfinity, Gold) &&
                   c.MarkTower(tack, VanillaSprites.CoinIcon, 10, Gold) && c.MarkTower(tall, "", 10, Color.red), "The towers are marked");
            Assert(!c.MarkTower(dart, VanillaSprites.IceMonkeyIcon, 0, Ice) && !c.MarkTower(null!, "", 1, Ice), "Without a time or a tower");
        });
        yield return WaitFrames(60);
        yield return DrawFrames();
        var marks = MarksOnMap(Boss);
        AssertEquals(marks.Count, 4, "Marks");
        AssertNear(marks[0].Share, 0.55f, 0.15f, "Half of its time is gone");
        AssertEquals(marks[1].Share, 0f, "One without an end stays whole");
        AssertEquals(OutlineOf(dart), Of(Ice), "The tower's outline");
        AssertEquals(OutlineOf(ninja), Of(Gold), "The other one's");
        var drawn = Drawn();
        AssertEquals(drawn.Length, 4, "Marks that are drawn");
        var place = dart.GetUnityDisplayNode().transform.position;
        // As the camera sees it, which looks down at an angle: right over the tower, and a little higher on the screen
        var at = Camera.main!.WorldToViewportPoint(place);
        Assert(drawn.Any(mark => Camera.main!.WorldToViewportPoint(mark.position) is var seen && Mathf.Abs(seen.x - at.x) < 0.002f && seen.y - at.y is > 0.01f and < 0.1f),
            $"The mark over the tower at {at.ToString()}: {string.Join(" ", drawn.Select(mark => Camera.main!.WorldToViewportPoint(mark.position).ToString()))}");
        yield return WaitFor(() => Drawn().Count(mark => mark.Find("Icon").GetComponent<SpriteRenderer>().sprite != null) == 3, "The three icons are loaded", 10);
        yield return PanelTestPictures.Picture("marks");

        // The time is up, and one is marked again with another look
        yield return WaitFrames(80);
        yield return InHook(c => c.MarkTower(ninja, VanillaSprites.IceMonkeyIcon, 60, Ice));
        yield return DrawFrames();
        AssertEquals(MarksOnMap(Boss).Count, 3, "One is over, and none came for the one that was marked already");
        AssertEquals((OutlineOf(dart), OutlineOf(ninja)), (plain, Of(Ice)), "The first has its own outline again, the other the new colour");

        // An upgrade gives a tower another body
        var body = ninja.GetUnityDisplayNode().gameObject.Pointer;
        ninja.UpdateRootModel(InGame.instance.GetGameModel().GetTowerFromId("NinjaMonkey-040"));
        yield return WaitFor(() => ninja.GetUnityDisplayNode() is { } now && now.gameObject.Pointer != body, "The new body", 5);
        yield return DrawFrames();
        yield return WaitFor(() => OutlineOf(ninja) == Of(Ice), "The new body is marked too", 5);

        // Taken off, sold, and all at once
        yield return InHook(c => AssertEquals((c.UnmarkTower(ninja), c.UnmarkTower(ninja)), (true, false), "Taken off, once"));
        AssertEquals(OutlineOf(ninja), plainNinja, "Its own outline again");
        yield return SellTower(tack);
        yield return WaitFrames(5);
        AssertEquals(MarksOnMap(Boss).Count, 1, "The sold one's went with it");
        yield return InHook(c => c.ReleaseTowers());
        AssertEquals((MarksOnMap(Boss).Count, OutlineOf(tall)), (0, plainTall), "All of them");

        // They go with the boss, and with the match
        yield return InHook(c => c.MarkTower(dart, "", 100, Ice));
        yield return DrawFrames();
        AssertEquals(OutlineOf(dart), Of(Ice), "Marked again");
        yield return BeatBoss();
        yield return WaitFrames(5);
        AssertEquals((MarksOnMap(Boss).Count, OutlineOf(dart)), (0, plain), "The mark went with the boss");
        yield return WaitFrames(150);
        yield return SpawnTier(2);
        yield return InHook(c => c.MarkTower(dart, VanillaSprites.IceMonkeyIcon, 100, Ice));
        yield return DrawFrames();
        yield return ToMainMenu();
        AssertEquals(MarksOnMap(Boss).Count, 0, "and with the match");
        yield return StartMatch();
        dart = PlaceTower("DartMonkey", -60, 20);
        yield return WaitFor(() => OutlineOf(dart) != null, "The tower is drawn", 10);
        AssertEquals(OutlineOf(dart), plain, "A tower of the next match, which gets the same body from the game's store");
        yield return ToMainMenu();
    }

    private static Transform[] Drawn()
    {
        var map = BossScreen.MapRoot()!;
        return Enumerable.Range(0, map.childCount).Select(map.GetChild).Where(child => child.name == "CustomBossTowerMark").ToArray();
    }

    private static string Of(Color color) => $"{color.r:0.00} {color.g:0.00} {color.b:0.00}";

    /// <summary>The colour of the tower's outline as it is drawn, or null for one that has none</summary>
    private static string? OutlineOf(Tower tower)
    {
        if (tower.GetUnityDisplayNode() is not { } node) return null;
        foreach (var renderer in node.GetComponentsInChildren<Renderer>())
        {
            var id = Shader.PropertyToID("_OutlineColor");
            if (renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(id)) continue;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return Of(block.HasColor(id) ? block.GetColor(id) : renderer.sharedMaterial.GetColor(id));
        }

        return null;
    }
}
