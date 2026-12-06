using System.Collections.Generic;
using Il2CppAssets.Scripts.Data.Boss;
using Il2CppAssets.Scripts.Models;

namespace CustomBossChallenge.Api;

/// <summary>
/// What <see cref="BossApi"/> needs to know about a boss: <see cref="ModCustomBoss"/>, which boss mods extend, is the only
/// implementation in the mod. It is its own interface so the tests can add bosses (good, broken and clashing) to a
/// <see cref="BossApi"/> of their own without Mod Helper finding them and adding them to the real list.
/// </summary>
internal interface IBossDefinition : IBossHooks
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

    /// <summary>The mod the boss comes from, for messages</summary>
    string SourceName { get; }

    /// <summary>Told its value when it is added</summary>
    void SetRegistered(BossType boss);

    int AddToGameModel(GameModel gameModel);
}
