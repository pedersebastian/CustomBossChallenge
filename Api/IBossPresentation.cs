namespace CustomBossChallenge.Api;

/// <summary>
/// How a boss shows itself (<see cref="ModCustomBoss"/>, #372), as <see cref="BossLooks"/> asks for it. Its own interface,
/// like <see cref="IBossHooks"/>, so the tests can give a boss in a match a look of their own without a boss on the list.
/// Everything is optional: a boss that says nothing looks like its host.
/// </summary>
internal interface IBossPresentation
{
    /// <summary>A sprite (a texture GUID) for the boss's portrait, or null for the host's</summary>
    string? PortraitSprite(bool elite) => null;

    /// <summary>A sprite for the small icon on the boss panel, or null for the host's</summary>
    string? HudIconSprite(bool elite) => null;

    /// <summary>
    /// Shows the boss's own look on the map in place of its host's effects: true when it did, false to have the host's
    /// effects shown as they are for a game boss
    /// </summary>
    bool ShowMapLook(BossMapContext context) => false;

    /// <summary>Takes the boss's map look away, whether or not it is showing: another boss's map is coming</summary>
    void HideMapLook() { }

    /// <summary>Once per frame, see <see cref="ModCustomBoss.OnUpdate"/></summary>
    bool OnUpdate(BossFrameContext context) => false;

    /// <summary>The main menu is up</summary>
    void OnMainMenu() { }

    /// <summary>The defeat screen opens, with this boss the one it shows</summary>
    void OnDefeatScreen(BossScreenContext context) { }

    /// <summary>The victory screen opens, with this boss the one it shows</summary>
    void OnVictoryScreen(BossScreenContext context) { }
}
