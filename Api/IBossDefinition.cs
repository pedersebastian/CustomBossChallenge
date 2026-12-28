using System.Collections.Generic;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;

namespace CustomBossChallenge.Api;

/// <summary>
/// What <see cref="BossApi"/> needs to know about a boss: <see cref="ModCustomBoss"/>, which boss mods extend, is the only
/// implementation in the mod. It is its own interface so the tests can add bosses (good, broken and clashing) to a
/// <see cref="BossApi"/> of their own without Mod Helper finding them and adding them to the real list.
/// </summary>
internal interface IBossDefinition : IBossHooks, IBossPresentation
{
    string BossName { get; }
    BossType Host { get; }
    int ApiVersion { get; }
    string MinCbcVersion { get; }
    IReadOnlyList<int> TierHealth { get; }
    IReadOnlyList<int> EliteTierHealth { get; }
    IReadOnlyList<float> TierSpeed { get; }
    IReadOnlyList<float> EliteTierSpeed { get; }
    bool IsAvailable { get; }
    double DifficultyWeight { get; }
    double SkullWeight { get; }
    int OwnSkulls { get; }
    int EliteOwnSkulls { get; }

    /// <summary>Health of tiers 6 to 10 (normal), or null for CBC's rule: tier 5's times 1.5 for each tier above it (#467)</summary>
    IReadOnlyList<int>? ExtraTierHealth => null;

    /// <summary>Health of the Elite tiers 6 to 10, or null for CBC's rule</summary>
    IReadOnlyList<int>? EliteExtraTierHealth => null;

    /// <summary>Speed of tiers 6 to 10 (normal), or null to keep tier 5's</summary>
    IReadOnlyList<float>? ExtraTierSpeed => null;

    /// <summary>Speed of the Elite tiers 6 to 10, or null to keep tier 5's</summary>
    IReadOnlyList<float>? EliteExtraTierSpeed => null;

    /// <summary>The colours of the look of tiers 6 to 10, like "#FF8800", or null for CBC's own</summary>
    IReadOnlyList<string>? ExtraTierColours => null;

    /// <summary>The colours of the body of normal tiers, from dark to light, or null for the host's own</summary>
    IReadOnlyList<string>? BodyColours => null;

    /// <summary>The colours of the body of Elite tiers</summary>
    IReadOnlyList<string>? EliteBodyColours => null;

    /// <summary>Whether CBC makes the abilities of tiers 6 to 10 stronger, as it does for the game's bosses (#467)</summary>
    bool AmplifiesExtraTiers => true;

    /// <summary>The boss's own round set in the game's JSON format, or null to play the host's (#371)</summary>
    string? RoundSetJson => null;

    /// <summary>What is wrong with the setup, or null; asked for every setup that has the boss, also while it isn't available</summary>
    string? SetupProblem(BossSetup setup) => null;

    /// <summary>How often Random picks it next to a game boss (1): 0 keeps it out of Random</summary>
    int RandomWeight => 1;

    /// <summary>Whether the website only offers the boss behind a hidden switch (#374)</summary>
    bool WebsiteHidden => false;

    /// <summary>The name the website shows for the boss, empty for <see cref="BossName"/> (#374)</summary>
    string WebsiteDisplayName => "";

    /// <summary>Where the boss's mod can be found, for the website's note that a setup needs it; empty for none (#374)</summary>
    string WebsiteLink => "";

    /// <summary>The portrait files the boss's mod gives the website, in web/public/bosses/: <c>Name.webp</c> and <c>NameElite.webp</c> (#374)</summary>
    IReadOnlyList<string> WebsitePortraits => [];

    /// <summary>The colour of the boss's badge on the website, like "#e8b923"; empty for the website's own default (#374)</summary>
    string WebsiteColour => "";

    /// <summary>The mod the boss comes from, for messages</summary>
    string SourceName { get; }

    /// <summary>Told its value when it is added</summary>
    void SetRegistered(BossType boss);

    /// <summary>Told why it was not added</summary>
    void SetRefused(string problem) { }

    int AddToGameModel(GameModel gameModel);
}
