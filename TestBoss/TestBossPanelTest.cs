using System;
using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Extensions;
using BTD_Mod_Helper.Api.Enums;
using CustomBossChallenge.Api;
using Il2CppAssets.Scripts.Simulation.Towers;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// A boss's own panel, its line about the selected tower and the bar of its shield (<see cref="BossPanel"/>,
/// <see cref="BossShieldBar"/>): what is shown, where, and that a match leaves none of it. With CBC_SCREENSHOTS set, and a window, it
/// saves pictures of them there.
/// </summary>
public class TestBossPanelTest : ToolkitTestBase
{
    /// <summary>One TowerText throws, on purpose</summary>
    protected override bool ExpectsHookFailures => true;

    protected override IEnumerator RunWithBoss()
    {
        yield return StartMatch();
        Tower monkey = null!;
        yield return InHook(c =>
        {
            Assert(!c.Panel.Visible, "Off until the boss turns it on");
            c.Panel.Text = "12%";
        });
        yield return DrawFrames();
        AssertEquals(PanelOnScreen(Boss), null, "Nothing on the screen yet");

        // Only text; then everything
        yield return InHook(c => c.Panel.Visible = true);
        yield return DrawFrames();
        AssertEquals(Shown(), "Text", "Only the text");
        AssertEquals(Part("Text")!.GetComponent<TMP_Text>().text, "12%", "The text");
        yield return PanelTestPictures.Picture("panel-text");

        yield return InHook(c =>
        {
            c.Panel.Icon = VanillaSprites.SnowflakePopIcon;
            c.Panel.Text = "Cold 64%";
            c.Panel.Gauge = 0.64f;
            c.Panel.GaugeColor = new Color(0.4f, 0.85f, 1f);
            c.Panel.GaugeMark = 0.8f;
            c.Panel.PipIcon = VanillaSprites.LivesIcon;
            c.Panel.MostPips = 3;
            c.Panel.Pips = 2;
        });
        yield return DrawFrames();
        AssertEquals(Shown(), "Gauge,GaugeBack,Icon,Mark,Pip0,Pip1,Pip2,Text", "Everything");
        AssertNear(Part("Gauge")!.GetComponent<Image>().fillAmount, 0.64f, 0.001f, "The gauge");
        Assert(Part("Pip1")!.GetComponent<Image>().color == Color.white && Part("Pip2")!.GetComponent<Image>().color != Color.white, "Two pips are lit");
        PanelTestPictures.OnTheScreen(PanelOnScreen(Boss)!, this);
        yield return PanelTestPictures.Picture("panel-all");

        // A long text gets smaller, and numbers that are none don't break the gauge
        yield return InHook(c =>
        {
            c.Panel.Text = "The frost has reached the towers beside the track";
            (c.Panel.Gauge, c.Panel.GaugeMark, c.Panel.Pips, c.Panel.MostPips) = (float.NaN, 7, 40, 25);
        });
        yield return DrawFrames();
        var text = Part("Text")!.GetComponent<TMP_Text>();
        Assert(text.fontSize < text.fontSizeMax, "A long text is smaller");
        AssertEquals(Part("Gauge")!.GetComponent<Image>().fillAmount, 0f, "A gauge that is no number");
        AssertEquals(Shown()!.Split(',').Count(part => part.StartsWith("Pip")), 10, "No more than ten pips");
        Assert(!Part("Mark")!.gameObject.activeSelf, "A mark outside the gauge");
        yield return PanelTestPictures.Picture("panel-long");

        // The shield has a bar by itself, and the panel moves under it
        var before = PanelOnScreen(Boss)!.transform.position.y;
        yield return InHook(c => (c.Panel.Text, c.Panel.Gauge, c.Panel.MostPips) = ("Cold 64%", 0.64f, 3));
        yield return InHook(c => c.AddShield(1000));
        yield return DrawFrames();
        AssertEquals(ShieldOnScreen, 1f, "A full shield");
        PanelTestPictures.OnTheScreen(ShieldBarOnScreen!, this);
        yield return PanelTestPictures.Picture("shield-full");

        Hurt(There, 400);
        yield return DrawFrames();
        AssertNear(ShieldOnScreen ?? -1, 0.6f, 0.001f, "Its bar after a hit");
        Assert(PanelOnScreen(Boss)!.transform.position.y < before, "The panel is under the bar");
        yield return PanelTestPictures.Picture("shield-hit");
        yield return InHook(c => c.ShieldBar.Visible = false);
        yield return DrawFrames();
        AssertEquals(ShieldOnScreen, null, "The boss turned it off");
        yield return InHook(c =>
        {
            (c.ShieldBar.Visible, c.ShieldBar.Icon, c.ShieldBar.Color) = (true, VanillaSprites.CoinIcon, new Color(1, 0.8f, 0.2f));
        });
        yield return DrawFrames();
        yield return PanelTestPictures.Picture("shield-gold");
        yield return InHook(c => c.RemoveShield());
        yield return DrawFrames();
        AssertEquals(ShieldOnScreen, null, "No shield, no bar");

        // The line about the tower the player has selected
        monkey = PlaceTower("DartMonkey", 0, 0);
        yield return InHook(c =>
        {
            c.Panel.TowerText = (boss, tower) => boss.FreezeSecondsLeft(tower) > 0 ? "Frozen" : null;
            c.Freeze(monkey, 30);
        });
        yield return DrawFrames();
        AssertEquals(TowerTextOnScreen, null, "No tower is selected");
        yield return SelectTower(monkey);
        yield return DrawFrames();
        AssertEquals(TowerTextOnScreen, "Frozen", "The selected tower is frozen");
        yield return PanelTestPictures.Picture("tower-line");
        yield return InHook(c => c.Panel.TowerText = (_, _) => throw new InvalidOperationException("the test's own"));
        yield return DrawFrames();
        AssertEquals((TowerTextOnScreen ?? "nothing", PanelOnScreen(Boss) != null), ("nothing", true), "One that throws says nothing, and the panel stays");
        yield return SelectTower(null);

        // Text on the map
        yield return InHook(c =>
        {
            Assert(c.ShowText("Frozen!", monkey) && c.ShowText("-$500", There, MapTextLook.Gold) && c.ShowText("متجمد!", 60, -40), "Texts on the map");
            Assert(!c.ShowText("", monkey) && !c.ShowText("Nowhere", float.NaN, 0), "No text, and no place");
        });
        yield return WaitFrames(15);
        yield return PanelTestPictures.Picture("map-text");

        // Rings on the map: at a point, round a tower and round the boss, as far as TowersNear reaches
        ClearBloons();
        var far = PlaceTower("DartMonkey", 60, 0);
        yield return InHook(c =>
        {
            Assert(c.ShowRing(-60, 40, 40, 2, new Color(1, 0.3f, 0.2f)) && c.ShowRing(monkey, 4, Color.cyan) &&
                   c.ShowRing(There, 60, float.PositiveInfinity, Color.yellow) && c.ShowRing(far, 100, Color.green), "The rings are shown");
            Assert(!c.ShowRing(0, 0, 0, 1, Color.red) && !c.ShowRing(0, 0, 10, 0, Color.red) && !c.ShowRing(float.NaN, 0, 10, 1, Color.red), "Without a width, a time or a place");
        });
        yield return WaitFrames(60);
        var rings = RingsOnMap(Boss);
        AssertEquals(rings.Count, 4, "Rings");
        AssertNear(rings[0].Share, 0.5f, 0.1f, "Half of its time is gone");
        AssertNear(rings[2].X, There.Position.X, 0.01f, "It follows the boss");
        AssertEquals(rings[2].Share, 0f, "One without an end never fills");
        // Where the game draws the tower
        var map = BossScreen.MapRoot()!;
        var drawn = Enumerable.Range(0, map.childCount).Select(map.GetChild).Where(child => child.name == "CustomBossRing").Select(ring => ring.position).ToList();
        AssertEquals(drawn.Count, 4, "Rings that are drawn");
        var display = monkey.GetUnityDisplayNode().transform.position;
        AssertNear(drawn.Min(at => new Vector2(at.x - display.x, at.z - display.z).magnitude), 0, 0.5f, "The ring round the tower on the screen");
        yield return PanelTestPictures.Picture("rings");
        yield return SellTower(far);
        yield return WaitFrames(75);
        AssertEquals(RingsOnMap(Boss).Count, 2, "One is over, and one went with its tower");
        yield return InHook(c => AssertEquals((c.HideRings(), c.HideRings()), (2, 0), "Taken away"));
        yield return InHook(c =>
        {
            var shown = 0;
            for (var i = 0; i < 100; i++) shown += c.ShowRing(i, 0, 10, 100, Color.red) ? 1 : 0;
            AssertEquals(shown, 64, "No more than this at once");
            c.HideRings();
            c.ShowRing(There, 30, 100, Color.red);
        });

        // Effects of the game, and a glow from the edges of the screen
        yield return InHook(c =>
        {
            Assert(c.ShowEffect("BombShooter", "Contact", -60, 40) && c.ShowEffect("MortarMonkey-500", "", 60, 40) && c.ShowEffect("Bfb", "Pop", 0, -40), "Effects");
            Assert(!c.GlowScreen(Color.red, 0) && !c.GlowScreen(Color.clear, 5) && !c.EndGlow(), "No time, no colour, and none to end");
            Assert(c.GlowScreen(new Color(1, 0.2f, 0.1f, 0.6f), float.PositiveInfinity), "It glows");
        });
        for (var i = 0; i < 6; i++)
        {
            yield return WaitFrames(4);
            yield return PanelTestPictures.Picture("effects-" + i);
        }

        yield return WaitFor(() => ScreenGlowNow is {a: > 0.59f}, "The glow is all there", 5);
        yield return PanelTestPictures.Picture("glow");
        yield return InHook(c => Assert(c.EndGlow() && !c.EndGlow(), "It ends once"));
        yield return WaitFor(() => ScreenGlowNow == null, "The glow is gone", 5);
        yield return InHook(c => c.GlowScreen(Color.blue, 1));
        yield return WaitFrames(90);
        yield return WaitFor(() => ScreenGlowNow == null, "Its time is up", 5);
        yield return InHook(c => c.GlowScreen(Color.blue, 100));

        // Turned off, and a new match has a new one that is off
        yield return InHook(c => c.Panel.Visible = false);
        yield return DrawFrames();
        AssertEquals(PanelOnScreen(Boss), null, "Turned off");
        yield return InHook(c =>
        {
            c.Panel.Visible = true;
            c.AddShield(100);
        });
        yield return DrawFrames();
        yield return ToMainMenu();
        AssertEquals(RingsOnMap(Boss).Count, 0, "The rings went with the match");
        AssertEquals(ScreenGlowNow, null, "So did the glow");
        yield return DrawFrames();
        Assert(GameObject.Find("CustomBossPanel") == null && GameObject.Find("CustomBossShield") == null, "Nothing is left on the main menu");
        yield return StartMatch();
        yield return DrawFrames();
        Assert(GameObject.Find("CustomBossPanel") == null && ShieldOnScreen == null, "A new match starts without");
        yield return ToMainMenu();
    }

    private static Transform? Part(string name) =>
        PanelOnScreen(Boss)?.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name);

    /// <summary>The parts of the panel that show, in the order of their names</summary>
    private static string? Shown() => PanelOnScreen(Boss) is { } there
        ? string.Join(",", there.GetComponentsInChildren<Transform>().Where(part => part.parent == there.transform).Select(part => part.name).OrderBy(name => name, StringComparer.Ordinal))
        : null;
}
