using System.Linq;
using CustomBossChallenge.Config;
using CustomBossChallenge.Persistence;
using Il2CppAssets.Scripts.Data.Boss;
using Newtonsoft.Json;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// A boss whose mod isn't installed (#373): its name is read from a file, a code or a tier list, kept, and written back as
/// it was, and the setup can't be played. Each test uses names of its own: the registry the mod reads files with is shared
/// by every test, and has no way to forget a name.
/// </summary>
public sealed class MissingBossTests
{
    private static readonly JsonSerializerSettings Settings = new() {Converters = {new BossNameConverter()}};

    /// <summary>
    /// A name no test has used, not in an earlier run either: Stryker runs the tests again and again in one process, where
    /// the shared registry already knows a fixed name after the first time, so nothing tested reading an unknown one
    /// </summary>
    private static string NewName() => $"Gone{System.Guid.NewGuid():N}"[..20] + "bloon";

    [Fact]
    public void A_name_nobody_registered_becomes_a_placeholder_that_keeps_it()
    {
        var registry = new BossRegistry();
        var info = registry.Resolve("Ghostbloon");
        Assert.NotNull(info);
        Assert.True(info.IsPlaceholder);
        Assert.True(registry.IsMod(info.Id));
        Assert.True(registry.IsMissing(info.Id));
        Assert.False(registry.IsAvailable(info.Id));
        Assert.Equal("Ghostbloon", registry.Name(info.Id));
        Assert.Same(info, registry.Resolve("ghostbloon"));
        Assert.DoesNotContain(info.Id, registry.Available());
        Assert.DoesNotContain(info.Id, registry.RandomPool());
        Assert.Contains(info.Id, registry.Ids);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2fast")]
    [InlineData("Ends1")]
    [InlineData("Random")]
    [InlineData("Has space")]
    public void A_name_that_no_boss_can_have_is_not_kept(string name)
    {
        Assert.Null(new BossRegistry().Resolve(name));
    }

    [Fact]
    public void A_game_boss_is_not_a_placeholder()
    {
        var registry = new BossRegistry();
        Assert.False(registry.Resolve("lych")!.IsPlaceholder);
        Assert.Equal(BossType.Lych, registry.Resolve("Lych")!.Id);
    }

    [Fact]
    public void A_boss_that_registers_later_takes_the_placeholders_place_under_the_same_value()
    {
        var registry = new BossRegistry();
        var placeholder = registry.Resolve("Latecomer")!;
        var (info, problem) = registry.Register("Latecomer", BossType.Vortex, source: "Late Mod");
        Assert.Null(problem);
        Assert.Equal(placeholder.Id, info!.Id);
        Assert.False(registry.IsMissing(info.Id));
        Assert.True(registry.IsAvailable(info.Id));
        Assert.Equal(BossType.Vortex, registry.Host(info.Id));
        Assert.Equal(registry.Ids.Distinct().Count(), registry.Ids.Length);

        // Another mod with the same name is still refused
        var (other, otherProblem) = registry.Register("Latecomer", BossType.Lych);
        Assert.Null(other);
        Assert.NotNull(otherProblem);
    }

    [Fact]
    public void A_missing_boss_in_a_file_is_written_back_as_it_was()
    {
        var options = JsonConvert.DeserializeObject<BossOptions>("{\"Boss\":\"Vanishedbloon\",\"Elite\":true}", Settings)!;
        Assert.True(BossList.IsMissing(options.Boss));
        Assert.Equal("Vanishedbloon", BossList.Name(options.Boss));

        var again = JsonConvert.SerializeObject(options.Sanitized(), Settings);
        Assert.Contains("\"Boss\":\"Vanishedbloon\"", again.Replace(" ", "").Replace("\n", "").Replace("\r", ""));
        Assert.Equal(options.Boss, JsonConvert.DeserializeObject<BossOptions>(again, Settings)!.Boss);
    }

    [Fact]
    public void A_number_or_an_enum_name_is_still_read_as_before()
    {
        Assert.Equal(BossType.Phayze, JsonConvert.DeserializeObject<BossOptions>("{\"Boss\":\"Phayze\"}", Settings)!.Boss);
        Assert.Equal(BossType.Vortex, JsonConvert.DeserializeObject<BossOptions>("{\"Boss\":2}", Settings)!.Boss);
    }

    [Fact]
    public void A_missing_boss_in_the_tiers_keeps_its_name_Elite_and_numbers()
    {
        const string list = "Lych,MisplacedbossElite@120/80,Random";
        var options = new BossOptions {Tiers = 3, TierBosses = list}.Sanitized();
        Assert.Equal(list, options.TierBosses);
        var (boss, elite) = options.BossOf(2);
        Assert.True(BossList.IsMissing(boss));
        Assert.Equal("Misplacedboss", BossList.Name(boss));
        Assert.True(elite);
        Assert.Equal(BossType.Lych, options.BossOf(1).Boss);
    }

    [Fact]
    public void A_tier_that_is_no_name_still_follows_the_setups_boss()
    {
        var options = new BossOptions {Boss = BossType.Vortex, Tiers = 2, TierBosses = ",@150/100"}.Sanitized();
        Assert.Equal(BossType.Vortex, options.BossOf(1).Boss);
        Assert.Equal(BossType.Vortex, options.BossOf(2).Boss);
    }

    [Fact]
    public void A_setup_with_a_missing_boss_holds_a_mod_boss_so_its_code_is_version_8()
    {
        Assert.True(JsonConvert.DeserializeObject<BossOptions>("{\"Boss\":\"Absentbloon\"}", Settings)!.UsesModBoss);
        Assert.True(new BossOptions {Tiers = 2, TierBosses = "Lych,Absenttier"}.UsesModBoss);
    }

    /// <summary>
    /// A mod boss only goes by its name: its number in a file is no boss at all, neither the mod's nor one of the game's,
    /// as a number never was one before the API
    /// </summary>
    [Fact]
    public void A_mod_bosss_number_in_a_file_is_no_boss()
    {
        var read = JsonConvert.DeserializeObject<BossOptions>($"{{\"Boss\":{(int) StandInBoss.Boss}}}", Settings)!.Boss;
        Assert.NotEqual(StandInBoss.Boss, read);
        Assert.False(BossList.IsModBoss(read));
        Assert.False(System.Enum.IsDefined(read));
    }

    [Fact]
    public void A_name_read_for_the_first_time_is_kept_from_a_file()
    {
        var name = NewName();
        var boss = JsonConvert.DeserializeObject<BossOptions>($"{{\"Boss\":\"{name}\"}}", Settings)!.Boss;
        Assert.True(BossList.IsMissing(boss));
        Assert.Equal(name, BossList.Name(boss));
    }

    [Fact]
    public void A_name_read_for_the_first_time_is_kept_from_a_tier()
    {
        var name = NewName();
        var tier = TierBossMath.Parse($"{name}Elite")[0];
        Assert.Equal(name, tier.Boss);
        Assert.True(tier.Elite);
    }

    [Fact]
    public void A_mod_boss_is_read_where_there_may_be_none()
    {
        Assert.Equal(StandInBoss.Boss, JsonConvert.DeserializeObject<BossType?>($"\"{StandInBoss.Name}\"", Settings));
        Assert.Null(JsonConvert.DeserializeObject<BossType?>("null", Settings));
    }
}
