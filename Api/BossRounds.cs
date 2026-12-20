using Il2CppAssets.Scripts.Unity.UI_New.InGame;

namespace CustomBossChallenge.Api;

/// <summary>The round of the match a boss's hooks ask about (#444)</summary>
internal static class BossRounds
{
    /// <summary>The round as the game shows it (1 for the first), or 0 when there is no game to ask</summary>
    internal static int Current => InGame.instance?.bridge is { } bridge ? bridge.GetCurrentRound() + 1 : 0;

    /// <summary>The round as the game counts it inside, 0 for the first</summary>
    internal static int CurrentIndex => InGame.instance?.bridge is { } bridge ? bridge.GetCurrentRound() : 0;
}
