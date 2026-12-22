using BTD_Mod_Helper;
using MelonLoader;
using MyBossMod;

[assembly: MelonInfo(typeof(ModMain), MyBossMod.ModHelperData.Name, MyBossMod.ModHelperData.Version, MyBossMod.ModHelperData.RepoOwner)]
// The assembly's version is the mod's, so the receipt of the in-game tests names the version that was tested (the csproj
// turns off the SDK's own AssemblyVersion, which would be 1.0.0)
[assembly: System.Reflection.AssemblyVersion(MyBossMod.ModHelperData.Version)]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6")]
[assembly: MelonGame("Ninja Kiwi", "BloonsTD6-Epic")]
// Loads after Custom Boss Challenge, whatever the names sort like
[assembly: MelonAdditionalDependencies("CustomBossChallenge")]

namespace MyBossMod;

/// <summary>The mod itself has nothing to do: the boss is <see cref="MyBoss"/>, which Mod Helper finds</summary>
public class ModMain : BloonsTD6Mod;
