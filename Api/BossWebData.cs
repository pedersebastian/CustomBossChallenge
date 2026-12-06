using System;
using System.Linq;
using CustomBossChallenge.Config;
using Newtonsoft.Json.Linq;

namespace CustomBossChallenge.Api;

/// <summary>
/// What the website knows about a boss a mod adds (#374): the file <c>web/src/data/modbosses/&lt;name&gt;.json</c>, written from
/// the boss's definition the way <c>WebDataTest</c> writes the game's own bosses. The numbers are the boss's per tier for the
/// preview, and its skulls are evenly spaced as many as <c>OwnSkulls</c>. A boss mod's tests write its file with this (#375),
/// and the website checks that its tests read the numbers back the same.
/// </summary>
internal static class BossWebData
{
    /// <summary>The file's name for a boss, in the folder the website reads: lower case, like its round set</summary>
    public static string FileName(string bossName) => "modbosses/" + bossName.ToLowerInvariant() + ".json";

    public static JObject Of(IBossDefinition boss)
    {
        var json = new JObject
        {
            ["name"] = boss.BossName,
            ["displayName"] = string.IsNullOrWhiteSpace(boss.WebsiteDisplayName) ? boss.BossName : boss.WebsiteDisplayName,
            ["host"] = boss.Host.ToString(),
            ["mod"] = boss.SourceName,
            ["link"] = boss.WebsiteLink,
            ["portraits"] = new JArray(boss.WebsitePortraits.Cast<object>()),
            ["minCbcVersion"] = boss.MinCbcVersion,
            ["hidden"] = boss.WebsiteHidden,
            ["colour"] = boss.WebsiteColour,
            ["rating"] = new JObject
            {
                ["weight"] = boss.DifficultyWeight,
                ["skullWeight"] = boss.SkullWeight,
                ["skulls"] = boss.OwnSkulls,
                ["eliteSkulls"] = boss.EliteOwnSkulls
            }
        };
        json["normal"] = Tiers(boss.TierHealth, boss.TierSpeed, boss.OwnSkulls);
        json["elite"] = Tiers(boss.EliteTierHealth, boss.EliteTierSpeed, boss.EliteOwnSkulls);
        return json;
    }

    private static JArray Tiers(System.Collections.Generic.IReadOnlyList<int> health, System.Collections.Generic.IReadOnlyList<float> speed, int skulls) =>
        new(Enumerable.Range(0, Math.Min(health.Count, speed.Count)).Select(index => new JObject
        {
            ["health"] = (float) health[index],
            ["speed"] = speed[index],
            ["skulls"] = new JArray(SkullMath.EvenlySpaced(skulls).Select(percent => (object) percent))
        }));
}
