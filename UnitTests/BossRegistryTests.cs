using System;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Api;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// The registry the boss API (#363) puts mod bosses in. Each test makes a registry of its own, so none depends on what
/// the others, or the stand-in boss, registered in <see cref="BossRegistry.Default"/>.
/// </summary>
public sealed class BossRegistryTests
{
    [Fact]
    public void Owned_ids_that_could_take_another_ones_bloons_are_told_about()
    {
        var registry = new BossRegistry();
        registry.Register("Alpha", BossType.Vortex);
        registry.Register("Beta", BossType.Lych);
        string[] Keys(params (string Boss, string[] Ids)[] bosses) => registry
            .OwnedIdProblems(bosses.Select(boss => (boss.Boss, (IReadOnlyCollection<string>) boss.Ids)).ToArray())
            .Select(problem => problem.Key).ToArray();

        Assert.Empty(Keys(("Alpha", ["AlphaMinion", "AlphaCollectorZomg", "AlphaCollectorZomgFortified"]), ("Beta", ["BetaMinion"])));
        Assert.Equal(["Alpha/OwnedBloonIds/Moab"], Keys(("Alpha", ["Moab"])));
        Assert.Equal(["Alpha/OwnedBloonIds/"], Keys(("Alpha", [""])));
        Assert.Equal(["Alpha/OwnedBloonIds/Alpha3", "Alpha/OwnedBloonIds/BetaElite2", "Alpha/OwnedBloonIds/Bloonarius1"],
            Keys(("Alpha", ["Alpha3", "BetaElite2", "Bloonarius1"])));
        // Shared by two: told once, naming both, even when each one's prefix rule can't see it
        Assert.Equal(["AlphaTwo/OwnedBloonIds/AlphaTwoMinion/Alpha"],
            Keys(("Alpha", ["AlphaTwoMinion"]), ("AlphaTwo", ["AlphaTwoMinion"])));
    }

    [Fact]
    public void A_frame_hook_stops_after_enough_failures_in_a_row()
    {
        var failures = new HookFailures();
        for (var i = 1; i < HookFailures.Limit; i++) Assert.False(failures.Failed());
        failures.Succeeded();
        for (var i = 1; i < HookFailures.Limit; i++) Assert.False(failures.Failed());
        Assert.False(failures.Stopped);
        Assert.True(failures.Failed());
        Assert.True(failures.Stopped);
        Assert.False(failures.Failed());
        failures.Succeeded();
        Assert.True(failures.Stopped);
    }

    [Fact]
    public void A_new_registry_has_only_the_games_bosses()
    {
        var registry = new BossRegistry();
        Assert.Equal(Enum.GetValues<BossType>(), registry.Ids);
        Assert.All(registry.Infos, info => Assert.False(info.IsMod));
        Assert.Equal("Lych", registry.Name(BossType.Lych));
    }

    [Fact]
    public void A_mod_boss_gets_a_value_above_the_games_and_plays_as_its_host()
    {
        var registry = new BossRegistry();
        var (info, problem) = registry.Register("Spike", BossType.Vortex);
        Assert.Null(problem);
        Assert.NotNull(info);
        Assert.True((int) info.Id >= BossRegistry.FirstModId);
        Assert.False(Enum.IsDefined(info.Id));
        Assert.True(registry.IsMod(info.Id));
        Assert.Equal(BossType.Vortex, registry.Host(info.Id));
        Assert.True(registry.TryParse("spike", out var parsed));
        Assert.Equal(info.Id, parsed);
        Assert.False(registry.TryParse(((int) info.Id).ToString(), out _), "A number is not a name");
    }

    [Fact]
    public void Only_a_mod_bosss_name_gives_the_name_of_its_host()
    {
        var registry = new BossRegistry();
        registry.Register("Spike", BossType.Vortex);
        Assert.Equal("Vortex", registry.HostNameOf("Spike"));
        Assert.Null(registry.HostNameOf("Vortex"));
        Assert.Null(registry.HostNameOf("Unknown"));
        Assert.Null(registry.HostNameOf(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1Spike")]
    [InlineData("Spike2")]
    [InlineData("Spike Boss")]
    [InlineData("Spike-Boss")]
    [InlineData("Æther")]
    [InlineData("SpikeElite")]
    [InlineData("spikeelite")]
    [InlineData("Random")]
    [InlineData("random")]
    [InlineData("Default")]
    [InlineData("default")]
    [InlineData("AVeryLongNameThatGoesOnAndOnAndOn")]
    [InlineData("Tombstone")]
    [InlineData("minilych")]
    [InlineData("DiamondbackHead")]
    public void Names_that_would_break_ids_tokens_or_codes_are_refused(string? name)
    {
        Assert.NotNull(BossRegistry.NameProblem(name));
        var registry = new BossRegistry();
        var (info, problem) = registry.Register(name, BossType.Bloonarius);
        Assert.Null(info);
        Assert.NotNull(problem);
        Assert.Equal(Enum.GetValues<BossType>().Length, registry.Ids.Length);
    }

    [Theory]
    [InlineData("Spike")]
    [InlineData("SpikeTwo")]
    [InlineData("Spike2Two")]
    [InlineData("Elite2Boss")]
    [InlineData("Tombstones")]
    public void Ordinary_names_are_fine(string name) => Assert.Null(BossRegistry.NameProblem(name));

    [Fact]
    public void A_name_that_is_taken_is_refused_in_any_case_and_the_first_boss_keeps_it()
    {
        var registry = new BossRegistry();
        var (first, _) = registry.Register("Spike", BossType.Bloonarius, source: "Mod One");
        var (second, problem) = registry.Register("SPIKE", BossType.Lych, source: "Mod Two");
        Assert.Null(second);
        Assert.Contains("Mod One", problem);
        Assert.Equal(first!.Id, registry.Info("spike")!.Id);

        var (lych, gameProblem) = registry.Register("lych", BossType.Lych);
        Assert.Null(lych);
        Assert.Contains("game's", gameProblem);
    }

    [Fact]
    public void A_host_that_is_not_one_of_the_games_bosses_is_refused()
    {
        var (info, problem) = new BossRegistry().Register("Spike", (BossType) 77);
        Assert.Null(info);
        Assert.NotNull(problem);
    }

    [Fact]
    public void Every_boss_but_Diamondback_can_be_a_host()
    {
        // A boss the game gets later is not a host until someone has tried it, so the list is spelled out here too
        var hosts = Enum.GetValues<BossType>().Where(host => new BossRegistry().Register("Spike", host).Boss != null);
        Assert.Equal([BossType.Bloonarius, BossType.Lych, BossType.Vortex, BossType.Dreadbloon, BossType.Phayze, BossType.Blastapopoulos], hosts);

        var (info, problem) = new BossRegistry().Register("Spike", BossType.Diamondback);
        Assert.Null(info);
        Assert.Contains("Diamondback", problem);
        Assert.Contains("Blastapopoulos", problem);
    }

    [Fact]
    public void Mod_bosses_are_listed_by_name_whatever_the_registration_order()
    {
        var one = new BossRegistry();
        one.Register("Bravo", BossType.Bloonarius);
        one.Register("Alpha", BossType.Bloonarius);
        var two = new BossRegistry();
        two.Register("Alpha", BossType.Bloonarius);
        two.Register("Bravo", BossType.Bloonarius);

        var expected = new[] {"Alpha", "Bravo"};
        Assert.Equal(expected, one.Infos.Where(info => info.IsMod).Select(info => info.Name));
        Assert.Equal(expected, two.Infos.Where(info => info.IsMod).Select(info => info.Name));
        Assert.Equal(Enum.GetValues<BossType>(), one.Ids.Take(Enum.GetValues<BossType>().Length));
    }

    [Fact]
    public void A_boss_is_available_when_it_says_so_and_a_check_that_throws_means_no()
    {
        var registry = new BossRegistry();
        var on = true;
        var (switched, _) = registry.Register("Switched", BossType.Bloonarius, () => on);
        var (broken, _) = registry.Register("Broken", BossType.Bloonarius, () => throw new InvalidOperationException("no"));
        Assert.True(registry.IsAvailable(switched!.Id));
        on = false;
        Assert.False(registry.IsAvailable(switched.Id));
        Assert.True(registry.IsKnown(switched.Id), "A boss that is off is still known, so a setup with it is kept");
        Assert.False(registry.IsAvailable(broken!.Id));
        Assert.DoesNotContain(broken.Id, registry.Available());
        Assert.Contains(BossType.Lych, registry.Available());
    }

    [Fact]
    public void A_model_id_has_to_match_the_whole_boss_name()
    {
        var registry = new BossRegistry();
        registry.Register("Lyc", BossType.Bloonarius);
        registry.Register("Spike", BossType.Bloonarius);

        var parsed = registry.ParseModelId("SpikeElite3");
        Assert.Equal(("Spike", true, 3), (parsed!.Value.Boss.Name, parsed.Value.Elite, parsed.Value.Tier));
        Assert.Equal("Spike", registry.ParseModelId("Spike1")!.Value.Boss.Name);
        Assert.Equal("Lych", registry.ParseModelId("Lych3")!.Value.Boss.Name);
        Assert.Null(registry.ParseModelId("Spike"));
        Assert.Null(registry.ParseModelId("Spike0"));
        Assert.Null(registry.ParseModelId("Spikes2"));
        Assert.Null(registry.ParseModelId("3"));
        Assert.Null(registry.ParseModelId(""));
        Assert.Null(registry.ParseModelId(null));
    }

    [Fact]
    public void A_boss_without_a_rating_counts_as_an_average_boss()
    {
        var registry = new BossRegistry();
        var (average, _) = registry.Register("Plain", BossType.Bloonarius);
        var (rated, _) = registry.Register("Hard", BossType.Bloonarius, rating: new BossRating(1, 0.3, 5, 8));
        Assert.Equal(BossRating.Average, average!.Rating);
        Assert.Equal(1, rated!.Rating!.Weight);
    }

    [Fact]
    public void Nothing_stored_holds_a_value_that_changes_between_runs()
    {
        // The value a mod boss gets depends on the order the bosses register, so a code or a file with it would mean
        // another boss next run. Everything stored goes by name.
        var registry = new BossRegistry();
        var (info, _) = registry.Register("Spike", BossType.Bloonarius);
        Assert.Equal("Spike", registry.Name(info!.Id));
        Assert.DoesNotContain(((int) info.Id).ToString(), BossOptions.BossIdOf(info.Id, true, 3));
    }

    /// <summary>A mod boss's id is never one of the game's and never given twice, also with a placeholder in between (#373)</summary>
    [Fact]
    public void Every_mod_boss_gets_an_id_of_its_own_above_the_games()
    {
        var registry = new BossRegistry();
        var first = registry.Register("Firstbloon", BossType.Lych).Boss!;
        var missing = registry.Resolve("Missingbloon")!;
        var second = registry.Register("Secondbloon", BossType.Vortex).Boss!;
        var third = registry.Register("Thirdbloon", BossType.Phayze).Boss!;

        BossType[] ids = [first.Id, missing.Id, second.Id, third.Id];
        Assert.All(ids, id => Assert.True((int) id >= BossRegistry.FirstModId, $"{id} is below {BossRegistry.FirstModId}"));
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Fact]
    public void A_boss_nobody_registered_is_not_available()
    {
        Assert.False(new BossRegistry().IsAvailable((BossType) 4321));
    }

    /// <summary>The log says why a boss mod's boss was left out (#363): the reason, not only that there is one</summary>
    [Theory]
    [InlineData("", "it has no name")]
    [InlineData("Frost5", "must not end with a digit")]
    [InlineData("Random", "is not a name for a boss")]
    [InlineData("Default", "the game's own round set")]
    [InlineData("ChimpsBoss", "a round set of CBC's own")]
    [InlineData("Tombstone", "one of the game's own bloons")]
    public void A_refused_name_says_why(string name, string reason)
    {
        Assert.Contains(reason, BossRegistry.NameProblem(name));
    }

    [Fact]
    public void A_refused_host_says_which_can_be_one()
    {
        Assert.Contains("only Bloonarius, Lych, Vortex, Dreadbloon, Phayze, Blastapopoulos can", BossRegistry.HostProblem(BossType.Diamondback));
    }

    /// <summary>The boss mod's author reads in the log what is wrong with an owned id, and what to do (#363)</summary>
    [Fact]
    public void Owned_id_problems_say_why()
    {
        var registry = new BossRegistry();
        registry.Register("Alpha", BossType.Vortex);
        string Message(params (string Boss, string[] Ids)[] bosses) => registry
            .OwnedIdProblems(bosses.Select(boss => (boss.Boss, (IReadOnlyCollection<string>) boss.Ids)).ToArray())
            .Single().Message;

        Assert.Equal("The boss Alpha lists an empty id in OwnedBloonIds", Message(("Alpha", [""])));
        Assert.Equal("The boss Alpha lists Alpha3 in OwnedBloonIds, which is a tier of a boss", Message(("Alpha", ["Alpha3"])));
        Assert.Equal("The boss Alpha lists Moab in OwnedBloonIds: it takes every bloon with that id, also one that isn't its own. " +
            "Start the ids of your bloons with the boss's name.", Message(("Alpha", ["Moab"])));
        Assert.Equal("The bosses Alpha and AlphaTwo both list AlphaTwoMinion in OwnedBloonIds: only the one on the map, or the last " +
            "there, is asked when it leaks", Message(("Alpha", ["AlphaTwoMinion"]), ("AlphaTwo", ["AlphaTwoMinion"])));
    }

    [Fact]
    public void A_taken_name_says_whose_it_is()
    {
        var registry = new BossRegistry();
        registry.Register("Takenbloon", BossType.Lych, source: "First Mod");
        Assert.Equal("the name Takenbloon is already taken by the boss of First Mod", registry.Register("Takenbloon", BossType.Vortex).Problem);
        Assert.Equal("the name Lych is one of the game's bosses", registry.Register("Lych", BossType.Vortex).Problem);

        registry.Register("Namelessbloon", BossType.Lych);
        Assert.Equal("the name Namelessbloon is already taken by the boss of another mod",
            registry.Register("Namelessbloon", BossType.Vortex).Problem);
    }
}

public sealed class CbcApiTests
{
    [Fact]
    public void Names_and_weights_are_the_registrys()
    {
        Assert.Equal(BossRegistry.MaxRandomWeight, CbcApi.MaxRandomWeight);
        foreach (var name in new[] {"MyBoss", "Mk2Boss", "", "2Fast", "Boss3", "BossElite", "Random", "chimpsboss", new string('a', 33)})
        {
            Assert.Equal(BossRegistry.NameProblem(name), CbcApi.NameProblem(name));
        }

        Assert.Null(CbcApi.NameProblem("MyBoss"));
        Assert.NotNull(CbcApi.NameProblem("Boss3"));
    }

    [Fact]
    public void A_boss_is_named_and_told_apart_from_the_games()
    {
        Assert.Equal("Lych", CbcApi.NameOf(BossType.Lych));
        Assert.False(CbcApi.IsModBoss(BossType.Lych));
        Assert.Equal(StandInBoss.Name, CbcApi.NameOf(StandInBoss.Boss));
        Assert.True(CbcApi.IsModBoss(StandInBoss.Boss));
        Assert.Equal(BossType.Bloonarius, CbcApi.HostOf(StandInBoss.Boss));
        Assert.Equal(BossType.Lych, CbcApi.HostOf(BossType.Lych));
    }

    [Fact]
    public void A_boss_for_the_same_or_an_older_api_is_fine()
    {
        Assert.Null(CbcApi.Problem(CbcApi.Version, null, "2.17.0"));
        Assert.Null(CbcApi.Problem(CbcApi.Version, "", "2.17.0"));
        Assert.Null(CbcApi.Problem(CbcApi.Version, "2.17.0", "2.17.0"));
        Assert.Null(CbcApi.Problem(CbcApi.Version, "2.16.9", "2.17.0"));
    }

    [Fact]
    public void A_boss_for_a_newer_api_or_cbc_is_refused_with_a_message()
    {
        Assert.NotNull(CbcApi.Problem(CbcApi.Version + 1, null, "2.17.0"));
        Assert.NotNull(CbcApi.Problem(0, null, "2.17.0"));
        Assert.Contains("2.18.0", CbcApi.Problem(CbcApi.Version, "2.18.0", "2.17.0"));
        Assert.NotNull(CbcApi.Problem(CbcApi.Version, "not a version", "2.17.0"));
    }

    [Fact]
    public void Versions_compare_without_what_follows_a_dash()
    {
        // #420: a lowest version with a suffix was no version, and a running version with one let every boss through
        Assert.Null(CbcApi.Problem(CbcApi.Version, "2.17.0-beta", "2.17.0"));
        Assert.Null(CbcApi.Problem(CbcApi.Version, "2.17.0-beta", "2.17.0-beta"));
        Assert.Null(CbcApi.Problem(CbcApi.Version, "2.17.0", "2.17.0+abc123"));
        Assert.NotNull(CbcApi.Problem(CbcApi.Version, "2.17.0", "2.16.1-beta"));
        Assert.NotNull(CbcApi.Problem(CbcApi.Version, "2.18.0-rc1", "2.17.0"));
    }

    [Fact]
    public void Rating_numbers_must_be_in_range()
    {
        Assert.Null(CbcApi.RatingProblem(0.5, 0.15, 4, 6));
        Assert.Null(CbcApi.RatingProblem(0, 0, 0, 0));
        Assert.Null(CbcApi.RatingProblem(CbcApi.MaxDifficultyWeight, CbcApi.MaxSkullWeight, CbcApi.MaxOwnSkulls, CbcApi.MaxOwnSkulls));
        Assert.Contains("DifficultyWeight", CbcApi.RatingProblem(double.NaN, 0.15, 4, 6));
        Assert.NotNull(CbcApi.RatingProblem(double.PositiveInfinity, 0.15, 4, 6));
        Assert.NotNull(CbcApi.RatingProblem(-0.1, 0.15, 4, 6));
        Assert.NotNull(CbcApi.RatingProblem(CbcApi.MaxDifficultyWeight + 0.1, 0.15, 4, 6));
        Assert.Contains("SkullWeight", CbcApi.RatingProblem(0.5, double.NaN, 4, 6));
        Assert.NotNull(CbcApi.RatingProblem(0.5, -0.01, 4, 6));
        Assert.Contains("OwnSkulls", CbcApi.RatingProblem(0.5, 0.15, -1, 6));
        Assert.Contains("EliteOwnSkulls", CbcApi.RatingProblem(0.5, 0.15, 4, CbcApi.MaxOwnSkulls + 1));
        // A boss that says nothing is fine
        var average = BossRating.Average;
        Assert.Null(CbcApi.RatingProblem(average.Weight, average.SkullWeight, average.Skulls, average.EliteSkulls));
    }

    [Fact]
    public void A_boss_older_than_the_oldest_api_run_is_refused()
    {
        Assert.Contains("needs an update", CbcApi.Problem(1, null, "2.17.0", oldest: 2, newest: 3));
        Assert.Null(CbcApi.Problem(2, null, "2.17.0", oldest: 2, newest: 3));
        Assert.Null(CbcApi.Problem(3, null, "2.17.0", oldest: 2, newest: 3));
        Assert.NotNull(CbcApi.Problem(4, null, "2.17.0", oldest: 2, newest: 3));
        Assert.InRange(CbcApi.OldestVersion, 1, CbcApi.Version);
    }

    [Fact]
    public void The_running_cbc_version_is_the_mods() => Assert.Equal(ModHelperData.Version, CbcApi.CbcVersion);

    [Fact]
    public void Tables_need_five_good_numbers_each()
    {
        int[] health = [100, 200, 300, 400, 500];
        float[] speed = [1, 1, 1, 1, 1];
        Assert.Null(CbcApi.TablesProblem(health, health, speed, speed));
        Assert.NotNull(CbcApi.TablesProblem(null, health, speed, speed));
        Assert.NotNull(CbcApi.TablesProblem(health[..4], health, speed, speed));
        Assert.NotNull(CbcApi.TablesProblem(health, [100, 200, 0, 400, 500], speed, speed));
        Assert.NotNull(CbcApi.TablesProblem(health, health, [1, 1, 1, 1, 0], speed));
        Assert.NotNull(CbcApi.TablesProblem(health, health, speed, [1, 1, float.NaN, 1, 1]));
        Assert.NotNull(CbcApi.TablesProblem(health, health, speed, [1, 1, float.PositiveInfinity, 1, 1]));
    }

    [Fact]
    public void A_name_that_is_a_round_set_of_CBCs_own_is_refused()
    {
        Assert.True(BossOptions.IsChimpsEventRoundSet("chimpsboss"));
        Assert.NotNull(BossRegistry.NameProblem("ChimpsBoss"));
        Assert.Null(BossRegistry.NameProblem("Standin"));
    }

    [Fact]
    public void Random_picks_a_boss_as_often_as_its_weight_and_the_lists_have_it_once()
    {
        var registry = new BossRegistry();
        var (heavy, _) = registry.Register("Heavy", BossType.Lych, randomWeight: 3);
        var (off, _) = registry.Register("Quiet", BossType.Lych, randomWeight: 0);
        var (huge, _) = registry.Register("Huge", BossType.Lych, randomWeight: 1000);

        var pool = registry.RandomPool();
        Assert.Equal(3, pool.Count(boss => boss == heavy!.Id));
        Assert.DoesNotContain(off!.Id, pool);
        Assert.Equal(BossRegistry.MaxRandomWeight, pool.Count(boss => boss == huge!.Id));
        Assert.All(registry.Vanilla, boss => Assert.Single(pool, boss));
        Assert.Single(registry.Available(), off.Id);
    }

    [Fact]
    public void A_boss_that_is_not_available_is_not_in_the_random_pool()
    {
        var registry = new BossRegistry();
        var (gone, _) = registry.Register("Gone", BossType.Lych, () => false, randomWeight: 5);
        Assert.DoesNotContain(gone!.Id, registry.RandomPool());
    }

    [Fact]
    public void A_boss_with_rounds_has_a_round_set_of_its_name_and_one_without_plays_its_hosts()
    {
        var registry = new BossRegistry();
        var rounds = "{\"rounds\":[]}";
        var (own, _) = registry.Register("Mine", BossType.Lych, roundSetJson: () => rounds);
        var (plain, _) = registry.Register("Plain", BossType.Vortex);
        var (broken, _) = registry.Register("Broken", BossType.Vortex, roundSetJson: () => throw new InvalidOperationException());

        Assert.Same(own, registry.BossWithRoundSet("mine"));
        Assert.Null(registry.BossWithRoundSet("Mine"));
        Assert.Null(registry.BossWithRoundSet("plain"));
        Assert.Null(registry.BossWithRoundSet("broken"));
        Assert.Null(registry.BossWithRoundSet("lych"));
        Assert.Equal(rounds, registry.RoundSetJsonOf(own!.Id));
        Assert.Null(registry.RoundSetJsonOf(plain!.Id));
        Assert.Null(registry.RoundSetJsonOf(broken!.Id));
        Assert.Null(registry.RoundSetJsonOf((BossType) 4321));
    }

    [Fact]
    public void The_rounds_are_asked_for_when_they_are_needed()
    {
        var registry = new BossRegistry();
        var rounds = "one";
        var (own, _) = registry.Register("Late", BossType.Lych, roundSetJson: () => rounds);
        Assert.Equal("one", registry.RoundSetJsonOf(own!.Id));
        rounds = "two";
        Assert.Equal("two", registry.RoundSetJsonOf(own.Id));
    }

    /// <summary>A boss mod's author reads in the log which table is wrong, and how (#363)</summary>
    [Fact]
    public void A_wrong_table_is_named()
    {
        int[] health = [100, 200, 300, 400, 500];
        float[] speed = [1, 1, 1, 1, 1];
        Assert.StartsWith("TierHealth needs a number for each of the 5 tiers", CbcApi.TablesProblem(null, health, speed, speed));
        Assert.StartsWith("EliteTierHealth has a health that is not above zero", CbcApi.TablesProblem(health, [1, 2, 0, 4, 5], speed, speed));
        Assert.StartsWith("TierSpeed needs a number for each of the 5 tiers", CbcApi.TablesProblem(health, health, null, speed));
        Assert.StartsWith("EliteTierSpeed needs", CbcApi.TablesProblem(health, health, speed, speed[..4]));
        Assert.StartsWith("TierSpeed has a speed that is not above zero", CbcApi.TablesProblem(health, health, [1, 1, 0, 1, 1], speed));
    }

    [Fact]
    public void A_refused_version_says_why()
    {
        Assert.Contains("is not a version of the boss API", CbcApi.Problem(0, null, "2.18.0"));
        Assert.Contains("update it", CbcApi.Problem(CbcApi.Version + 1, null, "2.18.0"));
        Assert.Contains("2.x, is not a version", CbcApi.Problem(CbcApi.Version, "2.x", "2.18.0"));
        Assert.Contains("has spaces around it", CbcApi.NameProblem(" Frost"));
    }

    /// <summary>A boss mod finds CBC's skin mutator by this name, so it can't change after a release</summary>
    [Fact]
    public void The_skin_mutators_name_stays()
    {
        Assert.Equal("BossSkinMutator", CbcApi.BossSkinMutator);
    }
}
