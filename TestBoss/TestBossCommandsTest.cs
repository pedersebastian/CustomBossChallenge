using System.Collections;
using System.Linq;
using BTD_Mod_Helper.Api.Commands;
using CustomBossChallenge.Api;
using CustomBossChallenge.Commands;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.TestBoss;

/// <summary>The <c>boss</c> commands of the developer console, on the full test boss</summary>
public class TestBossCommandsTest : ToolkitTestBase
{
    private static T Command<T>() where T : ModCommand => GetContent<T>().Single();

    private string Do(ModCommand command, bool works = true)
    {
        var said = "";
        AssertEquals(command.Execute(ref said), works, $"boss {command.Command}: {said}");
        Log($"boss {command.Command}: {said}");
        return said;
    }

    protected override IEnumerator RunWithBoss()
    {
        AssertEquals(string.Join(" ", GetContent<ModCommand>().Where(command => command.ParentCommand is BossCommand).Select(command => command.Command).OrderBy(name => name)),
            "compare effects hurt list model play set skull sounds spawn state", "The commands");
        Assert(Do(Command<BossListCommand>()).Contains("TestBossFull, made from"), "The list has the test boss");
        // Without a game there is nothing to do it to
        var skull = Command<BossSkullCommand>();
        Do(skull, false);
        Do(Command<BossStateCommand>(), false);

        // Its numbers and the game's, of all five tiers
        var compare = Command<BossCompareCommand>();
        compare.Boss = "NoSuchBoss";
        Do(compare, false);
        (compare.Boss, compare.Elite) = ("TestBossFull", true);
        var table = Do(compare);
        Assert(table.Contains("Tier 1: TestBossFull 3,000 health") && table.Contains("Tier 5: TestBossFull 15,000 health"), "Its own numbers");
        AssertEquals(table.Split("    Bloonarius ").Length - 1, 5, "Bloonarius in every tier");

        // The names of sounds need no game
        var sounds = Command<BossSoundsCommand>();
        (sounds.From, sounds.Sound) = ("IceMonkey", null);
        Assert(Do(sounds).Contains("Freeze"), "The Ice Monkey's sounds");
        sounds.Sound = "Freeze";
        Do(sounds);
        sounds.Sound = "NoSuchSound";
        Do(sounds, false);
        foreach (var bloon in new[] {"Bfb", "Lych1", "Dreadbloon1", "Vortex1", "Bloonarius1", "Phayze1", "Blastapopoulos1"})
        {
            (sounds.From, sounds.Sound) = (bloon, null);
            Assert(Do(sounds).Contains("Pop"), $"{bloon}'s sounds");
        }

        sounds.From = "NoSuchMonkey";
        Do(sounds, false);

        // So do the names of effects, but to see one there must be a map
        var effects = Command<BossEffectsCommand>();
        foreach (var from in new[] {"BombShooter", "MortarMonkey-500", "IceMonkey", "WizardMonkey-050", "Bfb", "Lych1", "Blastapopoulos1"})
        {
            (effects.From, effects.Effect) = (from, null);
            var names = Do(effects).Split('\n');
            Assert(names.All(name => name.Trim().Length > 0) && names.Distinct().Count() == names.Length, $"{from}'s effects have a name each");
        }

        effects.Effect = "Pop";
        Do(effects, false);
        effects.From = "NoSuchMonkey";
        Do(effects, false);

        // Numbers that are tried out
        var set = Command<BossSetCommand>();
        (set.Boss, set.What, set.To) = ("testbossfull", null, null);
        AssertEquals(Do(set), "TestBossFull.Share = 0.5", "Its numbers");
        (set.What, set.To) = ("share", "0.75");
        AssertEquals(Do(set), "TestBossFull.Share = 0.75 (the code says 0.5)", "Changed");
        AssertEquals(TestBossFull.Share, 0.75f, "The number the boss reads");
        AssertEquals(Il2CppAssets.Scripts.Unity.Game.instance.model.GetBloon("TestBossFullElite3").maxHealth, 11250, "The next match's models are made with it");
        set.To = "0,9";
        Do(set, false);
        var bloons = Il2CppAssets.Scripts.Unity.Game.instance.model.bloons.Length;
        set.To = "2";
        Assert(Do(set, false).Contains("Too much of it"), "Models that can't be made with it");
        AssertEquals(Il2CppAssets.Scripts.Unity.Game.instance.model.GetBloon("TestBossFullElite3").maxHealth, 11250, "The old ones stay");
        AssertEquals(Il2CppAssets.Scripts.Unity.Game.instance.model.bloons.Length, bloons, "As many as before");
        (set.What, set.To, set.Reset) = (null, null, true);
        AssertEquals(Do(set), "TestBossFull.Share = 0.5", "Put back");
        AssertEquals(Il2CppAssets.Scripts.Unity.Game.instance.model.GetBloon("TestBossFullElite3").maxHealth, 9000, "The models too");
        (set.What, set.Reset) = ("NoSuchNumber", false);
        Do(set, false);

        var store = CustomBossRetries.Store;
        var play = Command<BossPlayCommand>();
        (play.Boss, play.Tier, play.Cash, play.Elite) = ("NoSuchBoss", 3, 7777, true);
        yield return Run(play, false);
        play.Boss = "TestBossFull";
        yield return Run(play, true);
        AssertEquals((TierOnMap, BossOnMap?.bloonModel.id), (3, "TestBossFullElite3"), "The boss it asked for");
        AssertEquals((InGame.instance.bridge.GetCurrentRound() + 1, InGame.instance.bridge.AreRoundsActive()), (81, true), "The round after the tier's own, under way");
        // The player's monkey knowledge may add to it
        Assert(InGame.instance.bridge.GetCash() >= 7777, $"The cash: {InGame.instance.bridge.GetCash()}");
        Assert(CustomBossRetries.Store != store, "The game keeps its rounds in a file of its own");
        yield return WaitFrames(200);

        skull.Skull = 0;
        Do(skull);
        yield return WaitFrames(3);
        AssertEquals(HookCalls(Boss, "OnSkull"), 1, "The next skull");
        skull.Skull = 1;
        Do(skull, false);
        skull.Skull = 3;
        Do(skull);
        yield return WaitFrames(3);
        AssertEquals(HookCalls(Boss, "OnSkull"), 3, "The third skull, past the second");
        skull.Skull = 99;
        Do(skull, false);

        yield return InHook(c => c.AddShield(50, 100));
        var state = Do(Command<BossStateCommand>());
        Assert(state.Contains("TestBossFullElite3") && state.Contains("Shield: 50 of 50") && state.Contains("OnSkull 3"), "The state");
        yield return InHook(c =>
        {
            c.RemoveShield();
            Assert(c.PlaySound("IceMonkey", "Freeze", 0.2f) && c.PlaySound("Bfb", "", 0.2f), "Sounds of a tower and of a bloon");
            Assert(c.ShowEffect("Bfb", "Pop", 0, 0) && c.ShowEffect("BombShooter", "", There, 2), "Effects of a bloon and of a tower");
            Assert(!c.ShowEffect("Bfb", "NoSuchEffect", 0, 0) && !c.ShowEffect("NoSuchMonkey", "", 0, 0) && !c.ShowEffect("Bfb", "Pop", 0, float.NaN) &&
                   !c.ShowEffect("Bfb", "Pop", 0, 0, 0), "Ones that aren't there, or nowhere");
            Assert(!c.PlaySound("IceMonkey", "NoSuchSound") && !c.PlaySound("", "Freeze") && !c.PlaySound("NoSuchMonkey", "Freeze"), "Ones that aren't there");
        });

        var hurt = Command<BossHurtCommand>();
        var health = There.health;
        hurt.Percent = -10;
        Do(hurt);
        Assert(There.health > health, "Healed");
        hurt.Percent = 1;
        health = There.health;
        Do(hurt);
        AssertNear(There.health, health - There.bloonModel.maxHealth * 0.01f, 1, "Hurt by a hundredth");

        var spawn = Command<BossSpawnCommand>();
        spawn.Tier = 99;
        yield return Run(spawn, false);
        spawn.Tier = 5;
        yield return Run(spawn, true);
        yield return WaitForEachFrame(() => TierOnMap == 5, "Tier 5");
        AssertEquals(HookCalls(Boss, "OnTierDefeated"), 0, "The one it takes the place of wasn't beaten");
        yield return ToMainMenu();
        Assert(CustomBossRetries.Store == store, "The player's own game is the one to continue again");
    }

    /// <summary>One that takes more than a frame</summary>
    private IEnumerator Run(ModCommand command, bool works)
    {
        var output = new ModCommand.Output();
        yield return command.Execute(output);
        Log($"boss {command.Command}: {output.resultText}");
        AssertEquals(output.success, works, $"boss {command.Command}: {output.resultText}");
    }
}
