using System;
using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data.Boss;
using Newtonsoft.Json;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Tests that switch the stand-in boss on run alone: it is shared by every test that lists the bosses
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StandInCollection
{
    public const string Name = "StandIn";
}

/// <summary>
/// A boss a mod adds next to the game's: its name, when it can be picked, and how it is stored
/// </summary>
[Collection(StandInCollection.Name)]
public sealed class BossListTests : IDisposable
{
    private readonly bool was = StandInBoss.Available;

    public void Dispose() => StandInBoss.Available = was;

    private static void TurnOn() => StandInBoss.Available = true;

    [Fact]
    public void A_mod_boss_has_a_name_of_its_own()
    {
        Assert.Equal("Standin", BossList.Name(StandInBoss.Boss));
        Assert.Equal("Lych", BossList.Name(BossType.Lych));
        Assert.True(BossList.TryParse("standin", out var boss));
        Assert.Equal(StandInBoss.Boss, boss);
        Assert.True(BossList.TryParse("Vortex", out boss));
        Assert.Equal(BossType.Vortex, boss);
        Assert.False(BossList.TryParse("100", out _), "A number is not a boss name");
        Assert.False(BossList.TryParse("Stand", out _));
        Assert.False(Enum.IsDefined(StandInBoss.Boss), "Standin must not be a value the game uses");
    }

    [Fact]
    public void Its_models_are_named_like_the_games()
    {
        Assert.Equal("Standin3", BossOptions.BossIdOf(StandInBoss.Boss, false, 3));
        Assert.Equal("StandinElite5", BossOptions.BossIdOf(StandInBoss.Boss, true, 5));
        Assert.Equal("StandinElite5", new BossOptions {Boss = StandInBoss.Boss, Elite = true, Tiers = 8}.SourceId(8));
    }

    [Fact]
    public void It_can_only_be_picked_when_it_is_available()
    {
        StandInBoss.Available = false;
        Assert.Equal(BossList.Vanilla, BossList.Available);
        Assert.Equal(TierBossMath.VanillaBosses, TierBossMath.Bosses);
        Assert.DoesNotContain("Standin", TierBossMath.Choices);
        Assert.False(BossList.IsAvailable(StandInBoss.Boss));
        Assert.True(BossList.IsKnown(StandInBoss.Boss), "A setup with it is still read");
    }

    [Fact]
    public void When_on_it_comes_after_the_games_bosses()
    {
        TurnOn();
        Assert.Equal([..BossList.Vanilla, StandInBoss.Boss], BossList.Available);
        Assert.Equal([..TierBossMath.VanillaBosses, "Standin"], TierBossMath.Bosses);
        Assert.Equal("Random", TierBossMath.Choices[^1]);
        Assert.Equal("Standin", TierBossMath.Choices[^2]);

        // Random tiers can get it, and stepping through the bosses passes it
        var resolved = TierBossMath.Resolve("Random", "Lych", false, 1, count => count - 1);
        Assert.Equal("Standin", resolved);
        Assert.Equal("Standin", TierBossMath.Step(new TierBoss("Diamondback", false), "Lych", false, 1).Boss);
        Assert.Equal("Random", TierBossMath.Step(new TierBoss("Standin", false), "Lych", false, 1).Boss);
    }

    [Fact]
    public void Random_tiers_never_get_it_when_it_is_off()
    {
        StandInBoss.Available = false;
        Assert.Equal("Diamondback", TierBossMath.Resolve("Random", "Lych", false, 1, count => count - 1));
        Assert.Equal("Random", TierBossMath.Step(new TierBoss("Diamondback", false), "Lych", false, 1).Boss);
    }

    [Fact]
    public void A_setup_with_it_keeps_it_even_when_it_is_off()
    {
        StandInBoss.Available = false;
        var options = new BossOptions {Boss = StandInBoss.Boss, Elite = true}.Sanitized();
        Assert.Equal(StandInBoss.Boss, options.Boss);
        Assert.True(options.UsesModBoss);

        var mixed = new BossOptions {Tiers = 3, TierBosses = "Lych,StandinElite@120/80"}.Sanitized();
        Assert.Equal("Lych,StandinElite@120/80", mixed.TierBosses);
        Assert.Equal((StandInBoss.Boss, true), mixed.BossOf(2));
        Assert.True(mixed.UsesModBoss);
        Assert.False(new BossOptions {Tiers = 1, TierBosses = ",StandinElite"}.UsesModBoss, "Tier 2 isn't played");
        Assert.False(new BossOptions().UsesModBoss);
    }

    [Fact]
    public void Files_store_it_by_name()
    {
        var options = new BossOptions {Boss = StandInBoss.Boss, SkullMode = SkullMode.EvenlySpaced};
        var json = JsonConvert.SerializeObject(options, FormatJson.WithEnumNames);
        Assert.Contains("\"Boss\": \"Standin\"", json);
        Assert.Contains("\"SkullMode\": \"EvenlySpaced\"", json);
        Assert.Equal(options, JsonConvert.DeserializeObject<BossOptions>(json, FormatJson.WithEnumNames));

        // The game's bosses are written and read as before
        var lych = JsonConvert.SerializeObject(new BossOptions {Boss = BossType.Lych}, FormatJson.WithEnumNames);
        Assert.Contains("\"Boss\": \"Lych\"", lych);
        Assert.Equal(BossType.Lych, JsonConvert.DeserializeObject<BossOptions>(lych, FormatJson.WithEnumNames)!.Boss);
        Assert.Equal(BossType.Vortex,
            JsonConvert.DeserializeObject<BossOptions>("{\"Boss\": 2}", FormatJson.WithEnumNames)!.Boss);
    }
}
