using System;
using System.Collections.Generic;
using System.Linq;
using CustomBossChallenge.Config;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>
/// Tier and spawn round calculations
/// </summary>
public class TierMathTests
{
    [Theory]
    [InlineData(1, 5, 1)]
    [InlineData(1, 6, 3)]
    [InlineData(1, 7, 4)]
    [InlineData(1, 8, 6)]
    [InlineData(1, 9, 7)]
    [InlineData(1, 10, 9)]
    [InlineData(4, 5, 4)]
    [InlineData(4, 10, 12)]
    [InlineData(1, 1, 1)]
    public void StrongSpawnCount_adds_one_and_a_half_per_tier_above_5_rounded_up(int tier5, int tier, int expected) =>
        Assert.Equal(expected, TierMath.StrongSpawnCount(tier5, tier));

    [Theory]
    [InlineData(27, 3, 5, 27)]
    [InlineData(27, 3, 6, 30)]
    [InlineData(27, 3, 10, 42)]
    [InlineData(-0.3, -0.05, 10, -0.55)]
    [InlineData(27, 3, 1, 27)]
    [InlineData(27, 3, 4, 27)]
    public void StepAbove5_adds_a_step_per_tier_above_5(double tier5, double step, int tier, double expected) =>
        Assert.Equal(expected, TierMath.StepAbove5(tier5, step, tier), 9);

    [Fact]
    public void StepAbove5_and_GrowAbove5_keep_to_their_limits()
    {
        Assert.Equal(0.75, TierMath.StepAbove5(2, -0.25, 10, min: 0.75));
        Assert.Equal(-0.9, TierMath.StepAbove5(-0.3, -0.5, 10, -0.9, 0));
        Assert.Equal(5, TierMath.GrowAbove5(18, 0.5, 10, min: 5));
        Assert.Equal(19, TierMath.GrowAbove5(19, 1.35, 5));
        Assert.Equal(19, TierMath.GrowAbove5(19, 1.35, 3));
        Assert.Equal(19 * 1.35 * 1.35, TierMath.GrowAbove5(19, 1.35, 7), 9);
    }

    /// <summary>
    /// The limits are for the tiers CBC adds: tier 5 and below keep the game's own value, even one outside them
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void StepAbove5_and_GrowAbove5_leave_the_games_tiers_as_they_are(int tier)
    {
        Assert.Equal(2, TierMath.StepAbove5(2, -0.25, tier, min: 3));
        Assert.Equal(-0.3, TierMath.StepAbove5(-0.3, -0.05, tier, -0.9, -0.5));
        Assert.Equal(18, TierMath.GrowAbove5(18, 0.5, tier, min: 20));
        Assert.Equal(18, TierMath.GrowAbove5(18, 1.35, tier, max: 10));
    }

    [Theory]
    [InlineData(100, 1, 100)]
    [InlineData(100, 4, 100)]
    [InlineData(100, 5, 100)]
    [InlineData(100, 6, 150)]
    [InlineData(100, 10, 350)]
    [InlineData(25, 7, 50)]
    [InlineData(2, 6, 3)]
    [InlineData(8, 10, 28)]
    public void WeakSpawnCount_adds_half_of_tier_5s_per_tier_above_5(int tier5, int tier, int expected) =>
        Assert.Equal(expected, TierMath.WeakSpawnCount(tier5, tier));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("x, 0, -5", null)]
    [InlineData(" 30,31; 90  400 ", "30, 31, 90, 400")]
    [InlineData("1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12", "1, 2, 3, 4, 5, 6, 7, 8, 9, 10")]
    public void NormalizeRounds_keeps_the_rounds_a_setup_can_use(string? text, string? expected) =>
        Assert.Equal(expected, TierMath.NormalizeRounds(text));

    [Fact]
    public void NormalizeRounds_gives_the_same_spawn_rounds_for_every_number_of_tiers()
    {
        foreach (var text in new[] {"80, 40, 41", "x 50;;55 2000 -3 60 61 62 63 64 65 66 67 68", "999, 999, 1"})
        {
            for (var tiers = TierMath.MinTiers; tiers <= TierMath.MaxTiers; tiers++)
                Assert.Equal(TierMath.SpawnRounds(tiers, text), TierMath.SpawnRounds(tiers, TierMath.NormalizeRounds(text)));
        }
    }

    [Theory]
    [InlineData(5, "40, 60, 80, 100, 120")]
    [InlineData(7, "40, 60, 80, 100, 120, 140, 160")]
    [InlineData(1, "40")]
    public void DefaultSpawnRounds_continue_every_20_rounds(int tiers, string expected) =>
        Assert.Equal(expected, Show(TierMath.DefaultSpawnRounds(tiers)));

    [Theory]
    [InlineData(40, 20, 5, "40, 60, 80, 100, 120")]
    [InlineData(25, 10, 7, "25, 35, 45, 55, 65, 75, 85")]
    [InlineData(60, 1, 3, "60, 61, 62")]
    [InlineData(10, 0, 3, "10, 11, 12")]
    public void EvenRounds_keep_their_spacing_for_any_tier_count(int first, int gap, int tiers, string expected) =>
        Assert.Equal(expected, Show(TierMath.SpawnRounds(tiers, TierMath.EvenRounds(first, gap))));

    [Theory]
    [InlineData("40, 60, 80", 20, 40, 20)]
    [InlineData("30, 35, 90", 20, 30, 5)]
    [InlineData("70", 15, 70, 15)]
    [InlineData("", 20, TierMath.FirstSpawnRound, 20)]
    public void FirstAndGap_read_the_first_two_tiers(string rounds, int gap, int first, int expectedGap) =>
        Assert.Equal((first, expectedGap), TierMath.FirstAndGap(TierMath.ParseRounds(rounds).ToArray(), gap));

    [Theory]
    [InlineData("40, 50, 60", 49, 1, 10)]
    [InlineData("40, 50, 60", 59, 2, 10)]
    [InlineData("40, 45, 80", 79, 2, 35)]
    [InlineData("40, 45, 80", 90, 3, 20)]
    [InlineData("40, 41", 40, 1, 1)]
    [InlineData("40, 51, 80, 100, 120", 50, 1, 11)]
    [InlineData("40, 51, 80, 100, 120", 139, 5, 20)]
    [InlineData("40", 59, 1, TierMath.RoundsBetweenTiers)]
    public void TimeLimit_is_the_rounds_until_the_next_tier_or_the_end(string rounds, int round, int tier, int between) =>
        Assert.Equal((tier, between), TierMath.TimeLimit(TierMath.ParseRounds(rounds).ToArray(), round));

    [Theory]
    [InlineData("40, 60, 80", true)]
    [InlineData("40", true)]
    [InlineData("40, 50, 60", false)]
    [InlineData("40, 45, 80", false)]
    public void EvenlySpaced_counts_the_last_tiers_20_rounds(string rounds, bool expected) =>
        Assert.Equal(expected, TierMath.EvenlySpaced(TierMath.ParseRounds(rounds).ToArray()));

    [Theory]
    [InlineData("40, 60, 80", 45, 40)]
    [InlineData("40, 51, 80", 79, 51)]
    [InlineData("40, 51, 80", 51, 51)]
    [InlineData("40, 51, 80", 95, 80)]
    [InlineData("40, 51, 80", 12, 40)]
    // No tiers: the first tier's round, as if the default one were there
    [InlineData("", 50, 40)]
    public void CheckpointRound_is_where_the_current_tier_arrived(string rounds, int round, int expected) =>
        Assert.Equal(expected, TierMath.CheckpointRound(TierMath.ParseRounds(rounds).ToArray(), round));

    [Theory]
    [InlineData("40, 60, 80", 45, 45, true)]
    [InlineData("40, 60, 80", 45, 44, false)]
    [InlineData("40, 60, 80", 45, 40, true)]
    [InlineData("40, 60, 80", 45, 60, true)]
    [InlineData("40, 60, 80", 81, 39, false)]
    [InlineData("40, 41, 42", 42, 41, true)]
    public void KeepSnapshot_keeps_the_latest_round_and_the_tiers_rounds(string rounds, int latest, int round, bool expected) =>
        Assert.Equal(expected, TierMath.KeepSnapshot(TierMath.ParseRounds(rounds).ToArray(), latest, round, [40, 41, 60]));

    [Theory]
    // Tier 1's round 40 ended before round 39 did, so 41 was saved without it: the round before it stands in for it
    [InlineData(41, 39, true, "39, 41")]
    [InlineData(41, 38, false, "38, 39, 41")]
    [InlineData(41, 39, false, "39, 40, 41")]
    // Round 40 hasn't been passed yet, so its own snapshot may still come
    [InlineData(40, 39, false, "39, 40")]
    [InlineData(39, 38, false, "38, 39")]
    // Tier 2's round 42 was passed without one: 41 stands in, and 39 still for tier 1
    [InlineData(43, 41, true, "39, 41, 43")]
    [InlineData(43, 39, true, "39, 41, 43")]
    [InlineData(43, 40, true, "40, 43")]
    public void KeepSnapshot_keeps_the_round_before_a_tier_that_has_none(int latest, int round, bool expected, string saved) =>
        Assert.Equal(expected, TierMath.KeepSnapshot([40, 42], latest, round, TierMath.ParseRounds(saved).ToArray()));

    [Theory]
    [InlineData(41, "40, 41", 40)]
    [InlineData(41, "39, 41", 39)]
    [InlineData(43, "39, 41, 43", 41)]
    [InlineData(43, "40, 43", 40)]
    // Lost on the round the snapshot is of: that is Retry Last Round's
    [InlineData(40, "40", null)]
    [InlineData(39, "39", null)]
    // Lost on a round without a snapshot, the tier's own or a later one
    [InlineData(40, "39", 39)]
    [InlineData(41, "39", 39)]
    [InlineData(41, "", null)]
    [InlineData(41, "41", null)]
    public void CheckpointSnapshot_is_the_tiers_round_or_the_last_one_before_it(int lostRound, string saved, int? expected) =>
        Assert.Equal(expected, TierMath.CheckpointSnapshot([40, 42], lostRound, TierMath.ParseRounds(saved).ToArray()));

    /// <summary>Rounds end in any order, as in Apopalypse: whatever was saved, a tier that was passed can be gone back to</summary>
    [Fact]
    public void A_passed_tier_has_a_snapshot_to_go_back_to_whichever_rounds_were_saved()
    {
        int[] spawnRounds = [40, 42, 44];
        for (var pattern = 0; pattern < 1 << 8; pattern++)
        {
            var kept = new SortedSet<int> {38};
            for (var latest = 39; latest <= 46; latest++)
            {
                if ((pattern >> (latest - 39) & 1) == 0) continue;
                kept.Add(latest);
                kept.RemoveWhere(round => !TierMath.KeepSnapshot(spawnRounds, latest, round, kept.ToArray()));

                var lost = latest + 1;
                if (lost <= spawnRounds[0]) continue;
                var checkpoint = TierMath.CheckpointSnapshot(spawnRounds, lost, kept);
                Assert.True(checkpoint <= TierMath.CheckpointRound(spawnRounds, lost), $"{checkpoint} from {lost}, kept {string.Join(",", kept)}");
                Assert.True(kept.Count <= spawnRounds.Length + 1, $"{kept.Count} snapshots kept on round {latest}");
            }
        }
    }

    [Fact]
    public void Every_round_a_retry_or_continue_can_go_back_to_is_kept()
    {
        var spawnRounds = TierMath.ParseRounds("40, 47, 60").ToArray();
        var kept = new SortedSet<int>();
        for (var latest = 38; latest <= 80; latest++)
        {
            kept.Add(latest);
            kept.RemoveWhere(round => !TierMath.KeepSnapshot(spawnRounds, latest, round, kept.ToArray()));

            Assert.Contains(latest, kept);
            var checkpoint = TierMath.CheckpointRound(spawnRounds, latest);
            if (checkpoint <= latest) Assert.Contains(checkpoint, kept);
            Assert.True(kept.Count <= spawnRounds.Length + 1, $"{kept.Count} snapshots kept on round {latest}");
        }
    }

    [Theory]
    [InlineData("40, 60, 80, 100, 120", 140)]
    [InlineData("40, 51", 71)]
    [InlineData("", 60)]
    public void EndRound_gives_the_last_tier_20_rounds(string rounds, int expected) =>
        Assert.Equal(expected, TierMath.EndRound(TierMath.ParseRounds(rounds).ToArray()));

    [Theory]
    [InlineData(99, TierMath.MaxTiers)]
    [InlineData(0, TierMath.MinTiers)]
    [InlineData(-3, TierMath.MinTiers)]
    public void DefaultSpawnRounds_keep_the_tier_count_in_range(int tiers, int expected) =>
        Assert.Equal(expected, TierMath.DefaultSpawnRounds(tiers).Length);

    [Theory]
    [InlineData(5, null, "40, 60, 80, 100, 120")]
    [InlineData(5, "  ", "40, 60, 80, 100, 120")]
    [InlineData(3, "30, 50,70", "30, 50, 70")]
    [InlineData(4, "30;45", "30, 45, 65, 85")]
    [InlineData(2, "30, 50, 70", "30, 50")]
    public void SpawnRounds_use_the_players_rounds_and_continue_the_rest(int tiers, string? custom, string expected) =>
        Assert.Equal(expected, Show(TierMath.SpawnRounds(tiers, custom)));

    [Theory]
    [InlineData(3, "50, 50, 20", "50, 51, 52")]
    [InlineData(3, "40, 60, 50", "40, 60, 61")]
    public void SpawnRounds_that_dont_ascend_move_to_the_round_after_the_previous_tier(int tiers, string custom,
        string expected) =>
        Assert.Equal(expected, Show(TierMath.SpawnRounds(tiers, custom)));

    [Theory]
    [InlineData(2, "x, -5, 0, 60", "60, 80")]
    [InlineData(3, "40, 0, 80", "40, 80, 100")]
    public void SpawnRounds_skip_junk_and_the_later_rounds_move_up(int tiers, string custom, string expected) =>
        Assert.Equal(expected, Show(TierMath.SpawnRounds(tiers, custom)));

    [Theory]
    [InlineData(1, "5000", "1000")]
    [InlineData(2, "1000", "999, 1000")]
    [InlineData(3, "995, 2000", "995, 999, 1000")]
    public void SpawnRounds_stop_at_the_last_round_without_sharing_one(int tiers, string custom, string expected) =>
        Assert.Equal(expected, Show(TierMath.SpawnRounds(tiers, custom)));

    [Theory]
    [InlineData(null)]
    [InlineData("990")]
    [InlineData("1, 1, 1, 1, 1, 1, 1, 1, 1, 1")]
    [InlineData("1000, 900, 800")]
    public void SpawnRounds_always_give_every_tier_its_own_ascending_round(string? custom)
    {
        var rounds = TierMath.SpawnRounds(TierMath.MaxTiers, custom);

        Assert.Equal(TierMath.MaxTiers, rounds.Length);
        Assert.All(rounds.Zip(rounds.Skip(1)), pair => Assert.True(pair.First < pair.Second, Show(rounds)));
        Assert.InRange(rounds[^1], rounds[0], TierMath.MaxRound);
    }

    [Theory]
    [InlineData("40, 60;80 100", new[] {40, 60, 80, 100})]
    [InlineData("80, 40", new[] {80, 40})]
    [InlineData("abc, -1, 0, 1.5, 20", new[] {20})]
    [InlineData(null, new int[0])]
    public void ParseRounds_keep_positive_whole_numbers_in_the_given_order(string? text, int[] expected) =>
        Assert.Equal(expected, TierMath.ParseRounds(text));

    [Fact]
    public void ToGameRounds_count_from_zero_and_never_go_below_it() =>
        Assert.Equal(new[] {0, 0, 39, 59}, TierMath.ToGameRounds(new[] {0, 1, 40, 60}));

    [Theory]
    [InlineData("VortexElite7", 7)]
    [InlineData("Bloonarius10", 10)]
    [InlineData("Lych1", 1)]
    [InlineData("Moab", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void TierOf_reads_the_number_at_the_end_of_a_boss_id(string? id, int expected) =>
        Assert.Equal(expected, TierMath.TierOf(id));

    [Fact]
    public void Tier_1_and_0_percent_keep_the_games_values()
    {
        Assert.Equal(1, TierMath.SpeedFactor(1, 50));
        Assert.Equal(1, TierMath.HealthFactor(1, 100));
        Assert.Equal(1, TierMath.SpeedFactor(7, 0));
        Assert.Equal(1, TierMath.HealthFactor(7, 0));
    }

    [Theory]
    [InlineData(3, 20, 1.4)]
    [InlineData(3, -10, 0.8)]
    [InlineData(10, TierMath.MaxSpeedPerTier, TierMath.MaxSpeedFactor)]
    public void SpeedFactor_adds_the_percentage_for_every_tier_after_the_first(int tier, int percent, double expected) =>
        Assert.Equal(expected, TierMath.SpeedFactor(tier, percent), 9);

    [Theory]
    [InlineData(3, 50, 2)]
    [InlineData(5, 100, 5)]
    [InlineData(10, TierMath.MinHealthPerTier, TierMath.MinPerTierFactor)]
    public void HealthFactor_adds_the_percentage_and_never_drops_below_the_minimum(int tier, int percent,
        double expected) =>
        Assert.Equal(expected, TierMath.HealthFactor(tier, percent), 9);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 1.5)]
    [InlineData(7, 2.25)]
    public void ExtraTierFactor_gives_tiers_above_5_another_50_percent_each(int tier, double expected) =>
        Assert.Equal(expected, TierMath.ExtraTierFactor(tier), 9);

    [Theory]
    [InlineData(150, 0)]
    [InlineData(225, 10)]
    [InlineData(175, 5)]
    [InlineData(100, -5)]
    [InlineData(500, 45)]
    [InlineData(100000, TierMath.MaxHealthPerTier)]
    public void HealthPerTierFromExtraTierHealth_converts_the_old_setting(int extraTierHealth, int expected) =>
        Assert.Equal(expected, TierMath.HealthPerTierFromExtraTierHealth(extraTierHealth));

    [Theory]
    [InlineData(3000000, 2.25, 1, 6750000)]
    [InlineData(int.MaxValue, 1000, 1, TierMath.MaxGameHealth)]
    [InlineData(int.MaxValue, 1000, 20, TierMath.MaxGameHealth / 20)]
    [InlineData(int.MaxValue, 1000, 0.1, TierMath.MaxGameHealth)]
    [InlineData(1000, 0.0001, 1, 1)]
    public void ScaleHealth_never_overflows_or_drops_to_0(int health, double factor, double bossHealth, int expected) =>
        Assert.Equal(expected, TierMath.ScaleHealth(health, factor, bossHealth));

    [Fact]
    public void MaxModelHealth_leaves_room_for_Boss_Health() =>
        Assert.Equal(666_666_666, TierMath.MaxModelHealth(3));

    [Theory]
    [InlineData(-100, TierMath.MinSpeedPerTier)]
    [InlineData(20, 20)]
    [InlineData(100, TierMath.MaxSpeedPerTier)]
    public void ClampSpeedPerTier_keeps_the_slider_range(int percent, int expected) =>
        Assert.Equal(expected, TierMath.ClampSpeedPerTier(percent));

    private static string Show(int[] rounds) => TierMath.FormatRounds(rounds);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(1, false)]
    [InlineData(39, false)]
    [InlineData(40, false)]
    [InlineData(41, true)]
    public void A_start_round_after_the_first_tier_skips_it(int start, bool skips)
    {
        Assert.Equal(skips, TierMath.SkipsFirstTier(start, [40, 43]));
        Assert.Equal(skips, TierMath.SkipsFirstTier(start, []));
    }

    [Theory]
    [InlineData(-1, "Standard", "Easy", 1)]
    [InlineData(-1, "Standard", "Medium", 1)]
    [InlineData(-1, "Standard", "Hard", 3)]
    [InlineData(-1, "HalfCash", "Hard", 3)]
    [InlineData(-1, "Clicks", "Hard", 6)]
    [InlineData(-1, "Impoppable", "Hard", 6)]
    [InlineData(-1, "Deflation", "Easy", 31)]
    [InlineData(-1, null, null, 1)]
    [InlineData(1, "Clicks", "Hard", 1)]
    [InlineData(39, "Deflation", "Easy", 39)]
    public void StartRound_is_the_modes_own_when_the_challenge_has_none(int round, string? mode, string? difficulty, int expected) =>
        Assert.Equal(expected, TierMath.StartRound(round, mode, difficulty));

    [Fact]
    public void A_first_tier_before_round_40_is_skipped_by_a_start_after_it()
    {
        Assert.True(TierMath.SkipsFirstTier(31, [30, 50]));
        Assert.False(TierMath.SkipsFirstTier(30, [30, 50]));
    }

    [Theory]
    // Tier 1 beaten, tier 2's round 60 started without it: it comes on the next round that starts
    [InlineData(1, 1, 60, false, 2)]
    [InlineData(1, 1, 63, false, 2)]
    // Before its round, or with a boss (alive or dying) still on the map: the game's own round start decides
    [InlineData(1, 1, 59, false, null)]
    [InlineData(1, 1, 61, true, null)]
    // Tier 1 not beaten yet: the game ends it at tier 2's round, nothing to bring
    [InlineData(1, 0, 61, false, null)]
    // Before the first tier: a game started after its round is left as it is
    [InlineData(0, 0, 45, false, null)]
    // The last tier is beaten: no tier left
    [InlineData(3, 3, 90, false, null)]
    // Tier 2 already came (and is beaten): the next one is tier 3, on 80
    [InlineData(2, 2, 70, false, null)]
    [InlineData(2, 2, 80, false, 3)]
    public void A_tier_skipped_on_its_round_comes_on_the_next_round(int currentTier, int defeated, int spawned, bool bossOnMap,
        int? expected)
    {
        Assert.Equal(expected, TierMath.MissedTier([40, 60, 80], currentTier, defeated, spawned, bossOnMap));
    }
}
