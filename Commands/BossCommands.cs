using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BTD_Mod_Helper.Api.Commands;
using BTD_Mod_Helper.Extensions;
using CommandLine;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using CustomBossChallenge.Creator;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models.ServerEvents;
using Il2CppAssets.Scripts.Simulation.Bloons;
using Il2CppAssets.Scripts.Simulation.Track;
using Il2CppAssets.Scripts.Unity.Menu;
using Il2CppAssets.Scripts.Unity.Scenes;
using Il2CppAssets.Scripts.Unity.UI_New.InGame;
using UnityEngine;

namespace CustomBossChallenge.Commands;

/// <summary>
/// <c>boss</c> in Mod Helper's developer console: what the author of a boss mod does over and over while making it, without
/// playing forty rounds first. They work only in a custom game of this mod, which has no leaderboard, so they are no use for
/// cheating anywhere else. The same commands can be given to the game when it starts:
/// <c>BloonsTD6.exe --modhelper.run boss play MyBoss --tier=3</c>, with "=", as MelonLoader doesn't
/// start when the same word is there twice.
/// </summary>
public sealed class BossCommand : ModCommand
{
    public override string Command => "boss";

    public override string Help => "Custom Boss Challenge: start a game with a boss, and take it to what you want to see";

    public override bool Execute(ref string resultText) => ExplainSubcommands(out resultText);

    /// <summary>The boss manager of the custom game that is on, or null with why there is none in <paramref name="problem"/></summary>
    internal static BossBloonManager? Manager(ref string problem)
    {
        if (CustomBossState.IsActive && InGame.instance?.bridge?.Simulation is {GameOver: false} sim) return sim.map.spawner.bossBloonManager;
        problem = "This needs a custom game that is being played: start one with \"boss play\"";
        return null;
    }

    /// <summary>The boss on the map, or null with why there is none in <paramref name="problem"/></summary>
    internal static Bloon? OnMap(ref string problem)
    {
        if (Manager(ref problem) is not { } manager) return null;
        if (manager.CurrentBoss is {IsDestroyed: false} boss) return boss;
        problem = "No boss is on the map: \"boss spawn 1\" puts one there";
        return null;
    }

    internal static string Percent(float share) => (share * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    internal static string HealthOf(Bloon boss) => $"{boss.health} of {boss.bloonModel.maxHealth} health ({Percent(boss.health / (float) boss.bloonModel.maxHealth)})" +
                                                 (boss.IsInvulnerable ? ", and can't be hurt right now" : "");
}

/// <summary><c>boss list</c>: the bosses other mods add, and why one of them isn't there</summary>
public sealed class BossListCommand : ModCommand<BossCommand>
{
    public override string Command => "list";

    public override string Help => "Lists the bosses that mods have added, and why one wasn't";

    public override bool Execute(ref string resultText)
    {
        var bosses = GetContent<ModCustomBoss>();
        resultText = bosses.Count == 0
            ? "No mod has added a boss"
            : string.Join("\n", bosses.Select(boss => boss.IsRegistered
                ? $"{boss.BossName}, made from {boss.Host}{(BossList.IsAvailable(boss.Boss) ? "" : ", not available now")}"
                : $"{boss.BossName} is NOT added: {boss.RegistrationProblem}"));
        return true;
    }
}

/// <summary><c>boss play</c>: a custom game with a tier of the boss on the map at once</summary>
public sealed class BossPlayCommand : ModCommand<BossCommand>
{
    public override string Command => "play";

    public override string Help => "Starts a game with a tier of a boss on the map";

    [Value(0, Required = true, MetaName = "boss", HelpText = "The boss's name, a mod's or the game's")]
    public string Boss { get; set; } = "";

    [Option('t', "tier", Default = 1, HelpText = "The tier that comes first, 1 to 10")]
    public int Tier { get; set; } = 1;

    [Option('e', "elite", HelpText = "The Elite boss")]
    public bool Elite { get; set; }

    [Option('m', "map", Default = "Tutorial", HelpText = "The map, by the game's name for it")]
    public string Map { get; set; } = "Tutorial";

    [Option('c', "cash", Default = 100000, HelpText = "The cash to start with")]
    public int Cash { get; set; } = 100000;

    [Option('l', "lives", Default = 5000, HelpText = "The lives to start with")]
    public int Lives { get; set; } = 5000;

    [Option("health", Default = 1f, HelpText = "The match's Boss Health, 0.1 for a tenth")]
    public float Health { get; set; } = 1;

    [Option("speed", Default = 1f, HelpText = "The match's Boss Speed, 0.5 for half")]
    public float Speed { get; set; } = 1;

    [Option("chimps", HelpText = "In CHIMPS")]
    public bool Chimps { get; set; }

    [Option("event-rounds", HelpText = "With Boss Event Rounds")]
    public bool EventRounds { get; set; }

    public override IEnumerable<string> SuggestionsForValue(int index) =>
        index == 0 ? BossList.Available.Select(BossList.Name) : [];

    public override IEnumerator Execute(Output output)
    {
        output.success = false;
        if (!BossRegistry.Default.TryParse(Boss, out var boss))
        {
            output.resultText = $"There is no boss {Boss}: \"boss list\" says which mods' there are";
            yield break;
        }

        if (Tier < 1 || Tier > CbcApi.Tiers)
        {
            output.resultText = $"There are tiers 1 to {CbcApi.Tiers}";
            yield break;
        }

        // As the Boss Creator, which stays closed then
        if (!Patches.PatchCheck.AllInPlace)
        {
            output.resultText = $"This version of BTD6 changed what keeps custom games apart from your records: {string.Join(", ", Patches.PatchCheck.Missing!)}";
            yield break;
        }

        if (InGame.instance != null)
        {
            output.resultText = "Leave the game first: a new one is started from the menus";
            yield break;
        }

        yield return LeaveTitleScreen();
        if (!MenusReady)
        {
            output.resultText = "The main menu didn't open";
            yield break;
        }

        var options = new BossOptions {Boss = boss, Elite = Elite, Tiers = Math.Max(5, Tier), BossEventRounds = EventRounds}.Sanitized();
        var dcm = Challenge();
        // A game to try something in must not take the place of the player's own unfinished one
        CustomBossRetries.UseStoreForOneGame(new Persistence.ContinueStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CustomBossChallenge-boss-play.json")));
        CustomBossRetries.Store.Delete();
        if (BossGameLauncher.Launch(dcm, options) is { } problem)
        {
            CustomBossRetries.UseOwnStore();
            output.resultText = problem;
            yield break;
        }

        CloseConsole();
        var until = Time.realtimeSinceStartup + 120;
        // The first match of a session goes on loading for some seconds after its map is there, and then sets its first round
        while (Time.realtimeSinceStartup < until && InGame.instance is not {matchStarted: true, bridge.Simulation.map.spawner.bossBloonManager: not null}) yield return null;
        yield return new WaitForSecondsRealtime(1);
        var nothing = "";
        if (BossCommand.Manager(ref nothing) is not { } manager)
        {
            output.resultText = "The game didn't start: the log may say why";
            yield break;
        }

        // The round after the tier's own, so the game doesn't bring it a second time. Set here, as a game can't start past its first tier
        InGame.instance.bridge.SetRound(options.EffectiveSpawnRounds[Tier - 1], false);
        yield return Spawn(manager, Tier);
        output.success = true;
        output.resultText = $"{Boss} tier {Tier} is on the map, in round {BossRounds.Current}";
    }

    private static bool MenusReady => MenuManager.instance is { } menus && menus != null && menus.GetCurrentMenu() != null &&
                                     !menus.IsTransitioning && !menus.IsClosingOrOpeningMenu;

    /// <summary>
    /// A command that the game is started with is run at its title screen, where nothing is there yet to make a game of: on to the main
    /// menu, as if the player clicked, and until it stands still
    /// </summary>
    private static IEnumerator LeaveTitleScreen()
    {
        var until = Time.realtimeSinceStartup + 120;
        while (!MenusReady && Time.realtimeSinceStartup < until)
        {
            if (UnityEngine.Object.FindObjectOfType<TitleScreen>() is { } title && title != null) title.playButtonClicked = true;
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    /// <summary>
    /// In a round: the game starts none while a boss that came between two is on the map, and one that is asked for begins only with the
    /// next simulation frame. A game that is paused gets the boss without.
    /// </summary>
    internal static IEnumerator Spawn(BossBloonManager manager, int tier)
    {
        var bridge = InGame.instance.bridge;
        if (!bridge.AreRoundsActive()) bridge.StartRound();
        var until = Time.realtimeSinceStartup + 2;
        while (InGame.instance != null && !bridge.AreRoundsActive() && Time.realtimeSinceStartup < until) yield return null;
        if (InGame.instance != null) manager.SpawnBoss(tier, false);
    }

    private DailyChallengeModel Challenge()
    {
        var dcm = DailyChallengeModel.CreateDefaultEditorModel();
        dcm.map = Map;
        dcm.difficulty = Chimps ? "Hard" : "Medium";
        dcm.mode = Chimps ? BossOptions.ChimpsMode : "Standard";
        dcm.name = $"boss play {Boss}";
        dcm.startRules.cash = Cash;
        dcm.startRules.lives = dcm.startRules.maxLives = Lives;
        dcm.bloonModifiers.healthMultipliers.boss = Health;
        dcm.bloonModifiers.bossSpeedMultiplier = Speed;
        return dcm;
    }
}

/// <summary><c>boss compare</c>: a boss's numbers next to those of the game's own bosses, for balancing it</summary>
public sealed class BossCompareCommand : ModCommand<BossCommand>
{
    public override string Command => "compare";

    public override string Help => "Shows the health, speed and skulls of a boss's tiers next to the game's own bosses";

    [Value(0, Required = true, MetaName = "boss", HelpText = "The boss's name")]
    public string Boss { get; set; } = "";

    [Option('e', "elite", HelpText = "The Elite bosses")]
    public bool Elite { get; set; }

    public override IEnumerable<string> SuggestionsForValue(int index) => index == 0 ? BossList.All.Select(BossList.Name) : [];

    public override bool Execute(ref string resultText)
    {
        if (!BossRegistry.Default.TryParse(Boss, out var asked))
        {
            resultText = $"There is no boss {Boss}: {string.Join(", ", BossList.AllNames)}";
            return false;
        }

        var game = Il2CppAssets.Scripts.Unity.Game.instance.model;
        var lines = new List<string>();
        for (var tier = 1; tier <= CbcApi.Tiers; tier++)
        {
            if (Numbers(game, asked, tier) is not { } own)
            {
                resultText = $"{BossList.Name(asked)} has no model of tier {tier}";
                return false;
            }

            lines.Add($"Tier {tier}: {BossList.Name(asked)} {Text(own)}");
            var others = BossList.All.Where(boss => boss != asked && !BossList.IsModBoss(boss))
                .Select(boss => (Name: BossList.Name(boss), Numbers: Numbers(game, boss, tier))).Where(other => other.Numbers != null)
                .OrderBy(other => other.Numbers!.Value.Health).ToList();
            lines.AddRange(others.Select(other =>
                $"    {other.Name} {Text(other.Numbers!.Value)}: {Percent(own.Health / (double) other.Numbers.Value.Health)} of its health, {Percent(own.Speed / other.Numbers.Value.Speed)} of its speed"));
        }

        resultText = string.Join("\n", lines);
        return true;
    }

    private static string Percent(double share) => (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    private (int Health, float Speed, int Skulls)? Numbers(Il2CppAssets.Scripts.Models.GameModel game, BossType boss, int tier)
    {
        var id = BossOptions.BossIdOf(boss, Elite, tier);
        if (!game.DoesBloonExist(id)) return null;
        var model = game.GetBloon(id);
        return ((int) model.maxHealth, model.speed, ModCustomBoss.SkullsOf(model)?.Length ?? 0);
    }

    private static string Text((int Health, float Speed, int Skulls) of) => string.Format(CultureInfo.InvariantCulture,
        "{0:N0} health, speed {1:0.##}, {2} skull{3}", of.Health, of.Speed, of.Skulls, of.Skulls == 1 ? "" : "s");
}

/// <summary><c>boss spawn</c>: a tier on the map now</summary>
public sealed class BossSpawnCommand : ModCommand<BossCommand>
{
    public override string Command => "spawn";

    public override string Help => "Puts a tier on the map now, in place of the one that is there";

    [Value(0, Required = true, MetaName = "tier", HelpText = "The tier")]
    public int Tier { get; set; }

    public override IEnumerator Execute(Output output)
    {
        output.success = false;
        if (BossCommand.Manager(ref output.resultText) is not { } manager) yield break;
        if (Tier < 1 || Tier > manager.spawnRounds.Length)
        {
            output.resultText = $"This game has tiers 1 to {manager.spawnRounds.Length}";
            yield break;
        }

        if (manager.CurrentBoss is {IsDestroyed: false} there) there.Destroy();
        yield return BossPlayCommand.Spawn(manager, Tier);
        output.success = true;
        output.resultText = $"Tier {Tier} is on the map";
    }
}

/// <summary><c>boss skull</c>: the boss's health taken to just under a skull</summary>
public sealed class BossSkullCommand : ModCommand<BossCommand>
{
    public override string Command => "skull";

    public override string Help => "Hits the boss on the map down to one of its skulls";

    [Value(0, Default = 0, MetaName = "skull", HelpText = "Which, counted from 1; the next one when left out")]
    public int Skull { get; set; }

    public override bool Execute(ref string resultText)
    {
        if (BossCommand.OnMap(ref resultText) is not { } boss) return false;
        var max = boss.bloonModel.maxHealth;
        var shares = ModCustomBoss.SkullsOf(boss.bloonModel)?.OrderByDescending(share => share).ToArray() ?? [];
        var skull = Skull > 0 ? Skull : Array.FindIndex(shares, share => share * max < boss.health) + 1;
        if (skull < 1 || skull > shares.Length)
        {
            resultText = shares.Length == 0 ? "The boss has no skulls" : Skull > 0 ? $"The boss has {shares.Length} skulls" : "The boss is past its last skull";
            return false;
        }

        var at = (int) (shares[skull - 1] * (double) max);
        if (boss.health <= at)
        {
            resultText = $"The boss is past skull {skull} already: it has {BossCommand.HealthOf(boss)}";
            return false;
        }

        BossHits.Hurt(boss, boss.health - at);
        resultText = $"Skull {skull} of {shares.Length}, at {BossCommand.Percent(shares[skull - 1])}: the boss has {BossCommand.HealthOf(boss)}";
        return true;
    }
}

/// <summary><c>boss sounds</c>: the names <see cref="BossContext.PlaySound(string, string, float)"/> takes</summary>
public sealed class BossSoundsCommand : ModCommand<BossCommand>
{
    public override string Command => "sounds";

    public override string Help => "Lists the sounds of a tower or bloon, or plays one: what PlaySound in a boss's hooks takes";

    [Value(0, Required = true, MetaName = "from", HelpText = "The tower or bloon, like IceMonkey-Paragon or Lych3")]
    public string From { get; set; } = "";

    [Value(1, MetaName = "name", HelpText = "The sound to play: how its name begins")]
    public string? Sound { get; set; }

    public override bool Execute(ref string resultText)
    {
        if (BossSounds.Names(From) is not { } names)
        {
            resultText = $"The game has no tower or bloon {From}";
            return false;
        }

        if (string.IsNullOrEmpty(Sound))
        {
            resultText = names.Count == 0 ? $"{From} has no sounds" : string.Join("\n", names);
            return true;
        }

        var played = BossSounds.Play(From, Sound, 1);
        resultText = played ? $"Played {Sound} of {From}" : $"{From} has no sound {Sound}";
        return played;
    }
}

/// <summary><c>boss hurt</c>: the boss hit for a part of its health</summary>
public sealed class BossHurtCommand : ModCommand<BossCommand>
{
    public override string Command => "hurt";

    public override string Help => "Hits the boss on the map for a part of its most health";

    [Value(0, Required = true, MetaName = "percent", HelpText = "How much, 10 for a tenth; less than 0 heals it")]
    public float Percent { get; set; }

    public override bool Execute(ref string resultText)
    {
        if (BossCommand.OnMap(ref resultText) is not { } boss) return false;
        var amount = boss.bloonModel.maxHealth * Percent / 100;
        if (amount >= 0) BossHits.Hurt(boss, amount);
        else BossBody.Heal(boss, -amount);
        resultText = boss.IsDestroyed || boss.health <= 0 ? "The boss is beaten" : $"The boss has {BossCommand.HealthOf(boss)}";
        return true;
    }
}

/// <summary><c>boss state</c>: the boss on the map, and what its hooks have done in this match</summary>
public sealed class BossStateCommand : ModCommand<BossCommand>
{
    public override string Command => "state";

    public override string Help => "Shows the boss on the map, what it has on itself, and how often its hooks were called";

    public override bool Execute(ref string resultText)
    {
        if (BossCommand.Manager(ref resultText) is not { } manager) return false;
        var lines = new List<string>();
        if (manager.CurrentBoss is {IsDestroyed: false} boss)
        {
            var frame = (long) manager.sim.time.elapsed;
            lines.Add($"{boss.bloonModel.id}: {BossCommand.HealthOf(boss)}, at {boss.DistanceTraveled:0} of its track");
            if (ModCustomBoss.SkullsOf(boss.bloonModel) is {Length: > 0} skulls)
                lines.Add("Skulls at " + string.Join(", ", skulls.OrderByDescending(share => share).Select(BossCommand.Percent)));
            if (BossBody.Shield(boss) > 0) lines.Add($"Shield: {BossBody.Shield(boss)} of {BossBody.MaxShield(boss)}, {Seconds(BossBody.ShieldSecondsLeft(boss, frame))}");
            if (BossBody.SpeedMultiplier(boss) != 1) lines.Add($"Speed: {BossBody.SpeedMultiplier(boss)} times its own");
            if (boss.IsInvulnerable) lines.Add("It can't be hurt");
        }
        else
        {
            lines.Add("No boss is on the map");
        }

        foreach (var played in GetContent<ModCustomBoss>().Where(mod => mod.IsRegistered && CustomBossState.ActiveOptions?.Uses(mod.Boss) == true))
        {
            lines.Add($"{played.BossName}'s hooks: {HookTrace.CallsOf(played.BossName)}");
            if (BossHooks.StateOf(played.Boss) is { } state) lines.Add($"{played.BossName}'s SaveState: {state}");
        }

        lines.AddRange(HookTrace.FailureLines().Select(line => "THREW " + line));
        resultText = string.Join("\n", lines);
        return true;
    }

    private static string Seconds(float left) => float.IsPositiveInfinity(left) ? "until it is broken" : $"{left.ToString("0.0", CultureInfo.InvariantCulture)} s left";
}

/// <summary><c>boss effects</c>: the game's effects that <c>ShowEffect</c> takes, to find the right one by looking</summary>
public sealed class BossEffectsCommand : ModCommand<BossCommand>
{
    public override string Command => "effects";

    public override string Help => "Lists the effects of a tower or bloon, or shows one on the map: what ShowEffect in a boss's hooks takes";

    [Value(0, Required = true, MetaName = "from", HelpText = "The tower or bloon, like MortarMonkey-500 or Bfb")]
    public string From { get; set; } = "";

    [Value(1, MetaName = "name", HelpText = "The effect to show in the middle of the map: how its name begins")]
    public string? Effect { get; set; }

    [Option('s', "scale", Default = 1f, HelpText = "How big, 2 for twice the size")]
    public float Scale { get; set; } = 1;

    public override bool Execute(ref string resultText)
    {
        if (BossEffects.Names(From) is not { } names)
        {
            resultText = $"The game has no tower or bloon {From}";
            return false;
        }

        if (string.IsNullOrEmpty(Effect))
        {
            resultText = names.Count == 0 ? $"{From} has no effects" : string.Join("\n", names);
            return true;
        }

        if (BossCommand.Manager(ref resultText) is not { } manager) return false;
        var shown = BossEffects.Show(manager.sim, From, Effect, 0, 0, Scale);
        resultText = shown ? $"{Effect} of {From} is in the middle of the map" : $"{From} has no effect {Effect}";
        return shown;
    }
}

/// <summary><c>boss model</c>: tells about a boss's own model, or shows the boss with another file, to look at it without closing the game</summary>
public sealed class BossModelCommand : ModCommand<BossCommand>
{
    public override string Command => "model";

    public override string Help => "Tells what the BodyModel of a boss has: its parts and animations; or gives it a .glb file from the disk until the game is closed";

    [Value(0, Required = true, MetaName = "boss", HelpText = "The boss, as \"boss list\" writes it")]
    public string Boss { get; set; } = "";

    [Value(1, MetaName = "file", HelpText = "The .glb file to show in its place, just exported; in quotes when the path has spaces")]
    public string? File { get; set; }

    [Option('e', "elite", HelpText = "The Elite boss's")]
    public bool Elite { get; set; }

    [Option('r', "reset", HelpText = "Gives it the model its mod says again")]
    public bool Reset { get; set; }

    public override bool Execute(ref string resultText)
    {
        if (GetContent<ModCustomBoss>().FirstOrDefault(boss => boss.BossName.Equals(Boss, StringComparison.OrdinalIgnoreCase)) is not {IsRegistered: true} boss)
        {
            resultText = $"There is no boss {Boss}: \"boss list\" says which mods' there are";
            return false;
        }

        if ((Reset || !string.IsNullOrEmpty(File)) && InGame.instance != null)
        {
            resultText = "Making a model during a match crashes the game: go to the main menu first";
            return false;
        }

        if (Reset) Visuals.BodyModels.Reset(boss, Elite);
        else if (!string.IsNullOrEmpty(File))
        {
            if (!System.IO.File.Exists(File))
            {
                resultText = $"There is no file {File}";
                return false;
            }

            if (Visuals.BodyModels.Try(boss, Elite, File) is { } wrong)
            {
                resultText = $"{File} can't be shown. {wrong}";
                return false;
            }
        }

        var problem = Visuals.BodyModels.Problem(boss.Boss, Elite);
        resultText = Visuals.BodyModels.Of(boss.Boss, Elite) is { } model
            ? model.ToString()
            : problem != null ? $"The model of {boss.BossName} can't be shown. {problem}" : $"{boss.BossName} has no BodyModel: it looks like its host";
        return problem == null;
    }
}

/// <summary><c>boss set</c>: changes a number of a boss mod that has <see cref="TunableAttribute"/> while the game runs</summary>
public sealed class BossSetCommand : ModCommand<BossCommand>
{
    public override string Command => "set";

    public override string Help => "Lists the numbers of a boss that are marked [Tunable], or changes one until the game is closed";

    [Value(0, Required = true, MetaName = "boss", HelpText = "The boss, as \"boss list\" writes it")]
    public string Boss { get; set; } = "";

    [Value(1, MetaName = "number", HelpText = "What to change: the field's name, or its class and name for two that are the same")]
    public string? What { get; set; }

    [Value(2, MetaName = "value", HelpText = "What to change it to, with a point before the decimals")]
    public string? To { get; set; }

    [Option('r', "reset", HelpText = "Puts back what the code says: one, or all of them")]
    public bool Reset { get; set; }

    public override bool Execute(ref string resultText)
    {
        if (GetContent<ModCustomBoss>().FirstOrDefault(boss => boss.BossName.Equals(Boss, StringComparison.OrdinalIgnoreCase)) is not { } boss)
        {
            resultText = $"There is no boss {Boss}: \"boss list\" says which mods' there are";
            return false;
        }

        var values = TunableValue.In(boss.GetType().Assembly, out var problems);
        var chosen = string.IsNullOrEmpty(What)
            ? values
            : values.Where(value => value.Name.Equals(What, StringComparison.OrdinalIgnoreCase) || value.FullName.Equals(What, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrEmpty(What) && chosen.Count != 1 && !(Reset && chosen.Count > 0))
        {
            resultText = chosen.Count > 1
                ? "Which one: " + string.Join(", ", chosen.Select(value => value.FullName))
                : $"{boss.BossName} has no [Tunable] {What}: " + (values.Count == 0 ? "there are none" : string.Join(", ", values.Select(value => value.Name)));
            return false;
        }

        if (Reset)
        {
            foreach (var value in chosen) value.Reset();
        }
        else if (To != null && chosen[0].Set(To) is { } problem)
        {
            resultText = problem;
            return false;
        }

        // Its health and speed may come from the number
        if ((Reset || To != null) && BossApi.RemakeModels(boss) is { } failed)
        {
            resultText = $"The number is changed, but its models failed with it, so the next match has the old ones: {failed}";
            return false;
        }

        resultText = values.Count == 0 && problems.Count == 0
            ? $"{boss.BossName} has no numbers marked [Tunable]"
            : string.Join("\n", chosen.Select(value => $"{value.FullName} = {value.Text}" + (value.Changed ? $" (the code says {value.FirstText})" : ""))
                .Concat(string.IsNullOrEmpty(What) ? problems : []));
        return true;
    }
}
