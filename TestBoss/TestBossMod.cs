using BTD_Mod_Helper;
using CustomBossChallenge.TestBoss;
using MelonLoader;

[assembly: MelonInfo(typeof(TestBossMod), "CustomBossChallenge.TestBoss", "1.0.0", "pedersebastian")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]
// Loads after Custom Boss Challenge, whatever the names sort like; without it MelonLoader says so in the log
[assembly: MelonAdditionalDependencies("CustomBossChallenge")]

namespace CustomBossChallenge.TestBoss;

/// <summary>
/// The mod itself has nothing to do: the boss is <see cref="TestBossDefinition"/>, which Mod Helper finds because it
/// extends <c>ModCustomBoss</c>
/// </summary>
public sealed class TestBossMod : BloonsTD6Mod
{
}
