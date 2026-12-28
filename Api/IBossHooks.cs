using System.Collections.Generic;

namespace CustomBossChallenge.Api;

/// <summary>
/// The hooks of a boss (<see cref="ModCustomBoss"/>), as <see cref="BossHooks"/> calls them. Its own interface so the tests
/// can give a boss that is in a match hooks that count what they are called with, without a boss of their own on the list.
/// </summary>
internal interface IBossHooks
{
    void ChangeMatchModel(BossModelContext context) { }
    void ChangeExtraTier(BossExtraTierContext context) { }
    void OnMatchStart(BossMatchContext context) { }
    void OnMatchEnd(BossMatchContext context) { }
    string? SaveState(BossMatchContext context) => null;
    void OnRoundStart(BossMatchContext context) { }
    void OnTick(BossTickContext context) { }
    void OnSpawn(BossTierContext context) { }
    void OnTierDefeated(BossTierContext context) { }
    void OnLeak(BossTierContext context) { }
    void OnSkull(BossSkullContext context) { }
    IReadOnlyCollection<string> OwnedBloonIds => System.Array.Empty<string>();
    bool OnOwnedBloonLeaked(OwnedBloonContext context) => false;
    void OnOwnedBloonPopped(OwnedBloonContext context) { }
    bool IgnoresSkullSkips => false;
    bool IgnoresSlows => false;
}
