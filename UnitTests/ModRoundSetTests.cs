using System.Runtime.CompilerServices;
using CustomBossChallenge.Config;
using Il2CppAssets.Scripts.Data.Boss;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// A boss a mod adds with rounds of its own (#371): they are under its name in lower case, and CHIMPS plays them only when
/// the setup asks for the boss's own. Its stand-in is never available, so it is in no list of bosses.
/// </summary>
public class ModRoundSetTests
{
    private const string Set = "roundedstandin";

    private static BossType boss;

    [ModuleInitializer]
    internal static void Register()
    {
        var (info, problem) = BossRegistry.Default.Register("RoundedStandin", BossType.Lych, () => false, "the unit tests",
            new BossRating(0.5, 0.1, 0, 0), null,
            () => """{"rounds": [{"roundNumber": 1, "bloonGroups": [{"bloon": "Red", "count": 1, "start": 0, "duration": 0}]}]}""");
        boss = info?.Id ?? throw new System.InvalidOperationException($"RoundedStandin is not registered: {problem}");
    }

    [Fact]
    public void Its_rounds_are_its_own_set()
    {
        Assert.Equal(Set, BossOptions.BossEventRoundSet(boss));
        Assert.True(BossOptions.IsModRoundSet(Set));
        Assert.False(BossOptions.IsChimpsEventRoundSet(Set));
    }

    [Fact]
    public void Chimps_plays_them_only_when_asked()
    {
        Assert.Equal("chimpsboss", BossOptions.EventRoundSet(boss, BossOptions.ChimpsMode));
        Assert.Equal(Set, BossOptions.EventRoundSet(boss, BossOptions.ChimpsMode, ChimpsRounds.Own));
    }
}
