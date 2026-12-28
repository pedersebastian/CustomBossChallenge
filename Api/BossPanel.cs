using System;
using Il2CppAssets.Scripts.Simulation.Towers;
using UnityEngine;

namespace CustomBossChallenge.Api;

/// <summary>
/// A small panel of the boss's own on the screen, under the left end of its health bar: an icon, a line of text, a gauge and a row
/// of pips, each only when it is given. It is <see cref="BossContext.Panel"/> in the hooks. Set how it looks in
/// <c>OnMatchStart</c> and what it shows in <c>OnTick</c>, as often as you like: nothing is drawn again before it has changed.
/// <code>
/// public override void OnMatchStart(BossMatchContext context)
/// {
///     context.Panel.Icon = VanillaSprites.SnowflakePopIcon;
///     context.Panel.GaugeMark = 0.8f;
/// }
///
/// public override void OnTick(BossTickContext context)
/// {
///     context.Panel.Visible = context.IsAlive;
///     context.Panel.Text = $"{(int) cold}%";
///     context.Panel.Gauge = cold / 100;
/// }
/// </code>
/// CBC puts it on the screen, keeps it in its place on every screen format, and takes it away when the match is over. Every
/// match starts with a new one. Since CBC 2.19.0.
/// </summary>
public sealed class BossPanel
{
    internal BossPanel() { }

    /// <summary>
    /// Whether it is on the screen; off until you turn it on. It can be on between two tiers too, for what the boss keeps from one to the
    /// next.
    /// </summary>
    public bool Visible { get; set; }

    /// <summary>
    /// The picture at its left end: one of Mod Helper's <c>VanillaSprites</c>, or a picture of your mod's by
    /// <c>ModContent.GetSpriteReference&lt;ModMain>("Name").GUID</c>. Null for none.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>The line of text, in the player's language: CBC shapes it, so Arabic reads the right way. Made smaller to fit.</summary>
    public string Text { get; set; } = "";

    /// <summary>The colour of the text</summary>
    public Color TextColor { get; set; } = Color.white;

    /// <summary>How full the gauge under the text is, 0 to 1, or null for no gauge</summary>
    public float? Gauge { get; set; }

    /// <summary>The colour of what is full of the gauge</summary>
    public Color GaugeColor { get; set; } = new(1f, 0.8f, 0.2f);

    /// <summary>Where on the gauge there is a mark, 0 to 1, for what happens there; null for none</summary>
    public float? GaugeMark { get; set; }

    /// <summary>The picture of a pip, as <see cref="Icon"/>; without one there are no pips</summary>
    public string? PipIcon { get; set; }

    /// <summary>How many pips there are room for, at the right end: charges, stacks, lives left. 0 to 10.</summary>
    public int MostPips { get; set; }

    /// <summary>How many of them are lit</summary>
    public int Pips { get; set; }

    /// <summary>
    /// What to say about the tower the player has selected, on a line under the panel, or null to say nothing about it:
    /// <c>(boss, tower) => boss.IsFrozen(tower) ? "Frozen" : null</c>. Asked every frame that a tower is selected
    /// while the boss's match is on, also when the panel itself is off, so keep it quick.
    /// </summary>
    public Func<BossContext, Tower, string?>? TowerText { get; set; }
}

/// <summary>
/// How the bar of the boss's shield looks (<see cref="BossContext.AddShield(float)"/>), which CBC shows under the skulls for as long as
/// it has one. It is <see cref="BossContext.ShieldBar"/> in the hooks; set it in <c>OnMatchStart</c>. Since CBC 2.19.0.
/// </summary>
public sealed class BossShieldBar
{
    internal BossShieldBar() { }

    /// <summary>Whether the bar is shown; off for a boss that shows its shield in a way of its own</summary>
    public bool Visible { get; set; } = true;

    /// <summary>The colour of what is left of the shield</summary>
    public Color Color { get; set; } = new(0.45f, 0.75f, 1f);

    /// <summary>The picture at the bar's left end, as <see cref="BossPanel.Icon"/>; null for none</summary>
    public string? Icon { get; set; }

    /// <summary>For how many of its last seconds the bar of a shield with a time blinks</summary>
    public float BlinkSeconds { get; set; } = 3;
}
