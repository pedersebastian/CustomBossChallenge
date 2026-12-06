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
public static class BossWebData
{
    /// <summary>The file's name for a boss, in the folder the website reads: lower case, like its round set</summary>
    public static string FileName(string bossName) => "modbosses/" + bossName.ToLowerInvariant() + ".json";

    /// <summary>The website's file for a boss mod's boss, as JSON: what <c>web/src/data/modbosses/&lt;name&gt;.json</c> holds</summary>
    public static JObject Of(ModCustomBoss boss) => Of((IBossDefinition) boss);

    /// <summary>
    /// Writes the file into the website's data folder (<c>web/src/data</c>, as the folder <c>CBC_WEB_DATA</c> names) and
    /// returns its path: a boss mod's test calls this when its environment variable asks for it, and compares the file with
    /// <see cref="Of(ModCustomBoss)"/> otherwise, as CBC's <c>WebDataTest</c> does for its own
    /// </summary>
    public static string WriteTo(string webDataFolder, ModCustomBoss boss)
    {
        var path = System.IO.Path.Combine(webDataFolder, FileName(boss.BossName));
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, Of(boss).ToString(Newtonsoft.Json.Formatting.Indented).ReplaceLineEndings("\n") + "\n");
        return path;
    }

    internal static JObject Of(IBossDefinition boss)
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
