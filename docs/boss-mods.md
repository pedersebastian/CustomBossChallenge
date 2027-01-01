# Making a boss mod

How to add your own boss to Custom Boss Challenge (CBC) from a mod of your own. It needs CBC 2.18.0 or newer; what a newer
one has says so. Why the API is the way it is, is in [boss-api.md](boss-api.md).
For short pieces to copy, such as minions at a skull or freezing towers, see [boss-recipes.md](boss-recipes.md). New to this?
[boss-tutorial.md](boss-tutorial.md) makes a whole boss, step by step.

## What you need

- BTD6 with MelonLoader and [Mod Helper](https://github.com/gurrenm3/BTD-Mod-Helper), set up for making mods: Mod Helper
  puts a `btd6.targets` file in your `BTD6 Mod Sources` folder.
- A .NET SDK (8 or newer).
- `CustomBossChallenge.dll` in the game's `Mods` folder, from CBC's
  [releases](https://github.com/pedersebastian/CustomBossChallenge/releases). Put `CustomBossChallenge.xml` from the same
  release next to it, and your editor shows what each member of the API does.

## Start from the template

1. From a clone of this repository, run `tools/New-BossMod.ps1`: it copies [`templates/MyBossMod`](../templates/MyBossMod)
   into your `BTD6 Mod Sources` folder (by default the folder above the clone, so that `btd6.targets` is one level above the
   `.csproj`) and renames everything:

   ```powershell
   powershell -ExecutionPolicy Bypass -File tools/New-BossMod.ps1 -Name Frostbite -Host Lych -Owner your-github-name
   ```

   `-Name` is the boss's name (and the class), the mod is called `FrostbiteMod`. `-Host` is one of the game bosses, `-Owner`
   goes in `ModHelperData.cs` and `-Destination` is another folder. By hand instead: copy the template folder there and rename
   what says `MyBoss` and `MyBossMod`, as described below.
2. Run `dotnet build` in the copied folder. The DLL goes to the game's `Mods` folder.
3. Start the game. The Boss Creator has your boss (`MyBoss` in the unrenamed template) next to the game's bosses.

If you copied by hand, rename what says `MyBoss` and `MyBossMod`: the folder, the `.csproj`, `AssemblyName` and `RootNamespace` in it,
`ModHelperData.cs`, the namespace, the boss class and its `BossName`, the test class, `PROJECT_NAME` and `DLL_NAME` in
`.github/workflows/build.yml`, `thunderstore.toml` (your GitHub name too), `README.md` and `CHANGELOG.md`. The scripts,
`Play.ps1`, `Run-Tests.ps1` and `Check-Release.ps1`, need no changes.

What matters in the project:

- `<Dependencies>CustomBossChallenge</Dependencies>` in the `.csproj` references CBC's DLL from `Mods`.
- `[assembly: MelonAdditionalDependencies("CustomBossChallenge")]` loads your mod after CBC.
- `Dependencies = "pedersebastian/CustomBossChallenge"` in `ModHelperData.cs` is for your players: Mod Helper's mod browser
  offers them CBC with your mod (see [Publishing](#publishing)). It has nothing to do with the one in the `.csproj`.
- There is nothing to register: Mod Helper finds every class that extends `ModCustomBoss`.

## The smallest boss

[`MyBoss.cs`](../templates/MyBossMod/MyBoss.cs) is all of it:

| Member | What it is |
|---|---|
| `BossName` | The boss's name: what CBC shows, and what setups, share codes and the website store. Never change it once the boss is out. Letters and digits, starting with a letter, at most 32, not ending with a digit or `Elite`, not `Random`, `Default`, `ChimpsBoss` or `ChimpsBloonarius` in any case (the last three are round sets' names, and your round set is your name in lower case) and not a bloon the game's bosses bring (`Tombstone`, `MiniLych`, `DreadRockBloon`, `DiamondbackHead` and its like), without spaces around it, and not a name another boss has. |
| `Host` | The game boss it is made from, and plays as wherever the game needs one of its own: `Bloonarius` (the simplest), `Lych`, `Vortex`, `Dreadbloon`, `Phayze` or `Blastapopoulos`. CBC refuses `Diamondback`: its body is bloons of the game's own, which CBC makes no copies of. |
| `ApiVersion` | Write `=> CbcApi.Version`. See [Versions](#versions). |
| `TierHealth`, `EliteTierHealth` | Health of the five tiers, normal and Elite. |
| `TierSpeed` | Speed of the five tiers (the game's bosses go from about 1 to 2). `EliteTierSpeed` is the same unless you override it. |
| `ExtraTierHealth`, `EliteExtraTierHealth`, `ExtraTierSpeed`, `EliteExtraTierSpeed` | Optional (CBC 2.18.0): your own numbers for tiers 6 to 10, five each. Left out (null), a tier has 1.5 times the health of the one before it and tier 5's speed. |
| `BodyColours`, `EliteBodyColours` | Optional (CBC 2.19.0): colours of its own for the host's body, two to eight hex codes from the dark parts to the light ones. See [Colours of its own](#colours-of-its-own). |
| `BodyModel`, `EliteBodyModel`, `BodyModelSize` | Optional (CBC 2.19.0): a 3D model of its own in place of the host's body, a `.glb` file from Blender. See [A body of its own](#a-body-of-its-own). |
| `ExtraTierColours` | Optional (CBC 2.19.0): the colours of the glow, the outline and the stars of tiers 6 to 10, five hex codes like `"#FF8800"`. Left out (null), they go from yellow to red. |

A boss whose name or tables are wrong is left out, and `MelonLoader/Latest.log` says why. So does the boss's
`RegistrationProblem`, which the template's test shows when the boss isn't added. `CbcApi.NameProblem(name)` checks a name.

`BossName` is not Mod Helper's `Name` (which is your class's name) or `DisplayName`: CBC uses only `BossName`.

Other things a boss can say, all optional: `IsAvailable` (whether it can be picked now), `RandomWeight` (how often Random
picks it, 0 to 10, 1 as default), `DifficultyWeight`, `SkullWeight`, `OwnSkulls` and `EliteOwnSkulls` (for the
difficulty rating), `RoundSetJson` (its own rounds, in the game's round set JSON) and `SetupProblem` (why a setup can't
be played, as text for the player).

The difficulty rating counts a boss by how much harder it is than Bloonarius. Place yours among the game's bosses:

| Boss | `DifficultyWeight` | `SkullWeight` | `OwnSkulls` (Elite) |
|---|---|---|---|
| Bloonarius | 0 | 0.05 | 3 (7) |
| Vortex | 0.25 | 0.15 | 3 (7) |
| Dreadbloon | 0.5 | 0.2 | 3 (7) |
| Diamondback | 0.5 | 0.1 | 5 (7) |
| Blastapopoulos | 0.5 | 0.15 | 4 (7) |
| Lych | 0.75 | 0.2 | 5 (5) |
| Phayze | 1 | 0.3 | 3 (5) |
| A boss that says nothing | 0.5 | 0.15 | 4 (6) |

A boss whose numbers are outside these ranges is not added, and `RegistrationProblem` says which: `DifficultyWeight`
from 0 to `CbcApi.MaxDifficultyWeight` (2), `SkullWeight` from 0 to `CbcApi.MaxSkullWeight` (1), and skulls from 0 to
`CbcApi.MaxOwnSkulls` (10).

`SetupProblem` is asked often, also about setups that are never played: Random asks it before it draws your boss. Keep
it quick and change nothing in it.

`RoundSetJson` is first asked when the boss is added, before the main menu, and again whenever the rounds are needed.
Write the rounds in code with `BossRoundSet`, or read them from an embedded file
(see [Pictures, assets and texts](#pictures-assets-and-texts)). Don't give something you only load later, because a round set
that can't be read leaves the whole boss out.

```csharp
private static readonly string Rounds = new BossRoundSet()
    .Round(39).Bloons("White", 40, lasts: 12).Bloons("ZebraCamo", 20, start: 6, lasts: 8)   // all there is on round 39
    .AddTo(45).Bloons("Purple", 15)                                                         // with what the game has on 45
    .ToJson();

public override string? RoundSetJson => Rounds;
```

A round that isn't mentioned stays the game's. The times are in seconds: `start` is when the first bloon of the group comes, and
`lasts` how long it takes from the first to the last. `BossRoundSet` is new in CBC 2.19.0: set `MinCbcVersion`.

## The `using` lines

The examples below need these, besides what the template has:

```cs
using BTD_Mod_Helper;                        // ModHelper.Msg, for your own log lines
using BTD_Mod_Helper.Api;                    // ModContent
using BTD_Mod_Helper.Api.Enums;              // VanillaSprites
using BTD_Mod_Helper.Extensions;             // DoesBloonExist, SpawnBloons, AddCash, Localize, GetBloons
using CustomBossChallenge.Api;               // ModCustomBoss, CbcApi, CbcText and the hooks' contexts
using Il2Cpp;                                // BloonProperties
using Il2CppAssets.Scripts.Data.Boss;        // BossType
using Il2CppAssets.Scripts.Models;           // GameModel
using Il2CppAssets.Scripts.Models.Bloons;    // BloonModel
using Il2CppAssets.Scripts.Models.TowerSets; // TowerSet
using Il2CppAssets.Scripts.Simulation.Towers; // Tower
using Il2CppAssets.Scripts.Unity.UI_New.InGame; // InGame
using UnityEngine;                           // Color
```

The tests also need `using CustomBossChallenge.Api.Testing;` (`BossModTest`, `BossTestSetup`).

## What the host brings

A boss made from a host has all of the host's behaviours too: the models CBC makes are copies of the host's, so its skull
actions, timers and immunities come along unless you change them in `CreateModels` (see
[Change or remove what the host does](boss-recipes.md#change-or-remove-what-the-host-does)). They are copies: changing
them leaves the game's own boss alone. What each host does, from the game's own models (BTD6 58.1, tier 1; the numbers
grow with the tier and are others for Elite, and `Diamondback` is not a host):

| Host | What it does | Models to look at (`Il2CppAssets.Scripts.Models.Bloons.Behaviors`, some in `.Actions`) |
|---|---|---|
| Bloonarius | At its skulls it spews bloons ahead of itself and bleeds more around the track (30 Ceramic and 30 Green at tier 1; tier 5 has a Bad and 100 Rainbow). Nothing else: no healing, no immunity. Speed 1.25 to 1.5. | `HealthPercentTriggerModel`, `SpawnBloonsActionModel` |
| Lych | `LychBossSuperScriptModel` runs three timers: every 12 s it drains the buffs of towers within 100 and freezes them for 5 s, **every 9 s it regrows** (`HealSelfActionModel`: `healPercent` 0.015, that is 1.5 % of its health, and `bossSkullIncreasePercent` 0.2) and every 18 s it makes a tombstone (1 120 health at tier 1). It also goes ethereal by the action ids (slows, drops mutators, three souls), sends `MiniLych` out, and its worth is cut (`WorthReductionModel`). Speed 2.0 to 2.9. | `LychBossSuperScriptModel` (`drainInterval`, `regrowInterval`, `tombstoneInterval` and their action ids), `AbsorbTowerBuffsActionModel`, `HealSelfActionModel`, `LychTombstoneSpawnActionModel`, `WorthReductionModel` |
| Vortex | At a skull it turns invulnerable, stuns the towers within 60 for 16 s and blocks selling them, knocks back, and destroys and reflects projectiles. Every 5 s it destroys projectiles near it, and it has a speed buff for bloons (`speedBoost` 2.5). Speed 3.6 to 4.8. | `StunTowersInRadiusActionModel` (`stunDuration`, `blockTowerSelling`), `SetInvulnerableActionModel`, `ReflectProjectilesInRadiusActionModel`, `DestroyProjectilesInRadiusActionModel`, `BuffBloonSpeedModel`, `TimeTriggerModel` |
| Dreadbloon | At a skull it puts on armour (3 750 at tier 1), gets immune to some towers and sends rock bloons (a first pack of 5, then every 4 s) until the armour breaks. Speed 1.25 to 1.6. | `GenerateArmourActionModel`, `ApplyTowerSetImmunityModel`, `SpawnBloonsUntilArmourBreaksActionModel`, `DamageReductionModel` |
| Phayze | At a skull it turns invulnerable, redirects bloon spawns, puts on a camo shield (2 375 at tier 1) and dashes. Every 24 s it has timer effects for 12 s and throws camo bloons. Speed 0.8. | `RedirectBloonSpawnActionModel`, `GenerateShieldActionModel`, `DashForwardsActionModel`, `PhayzeBehaviorModel`, `ThrowBloonsActionModel`, `TimeTriggerModel`, `SetInvulnerableActionModel` |
| Blastapopoulos | Passively it cuts the range of towers near it (`rangeMultiplier` -0.08) and their ability cooldowns (`multiplier` -0.1). It throws fireballs that stun a tower for 1.5 s and leave a magma pool for 15 s, circles itself with six rocks at a skull, overheats (`maxHeatLevel` 1 750) and clears damage over time every 2 s. Speed 1 to 1.25. | `RangeReductionZoneModel`, `AbilityCooldownZoneModel`, `FireballActionModel`, `CreatePropsOnBloonActionModel`, `OverheatTriggerModel`, `RemoveAllDotActionModel` |

The skull actions are named in the host's `HealthPercentTriggerModel` (its `actionIds`) and the timed ones in a
`TimeTriggerModel`: a model you set to do nothing should stay, since they name it. To see what a host has in your game's
version, log it from a test:

<!-- snippet: -->
```csharp
foreach (var behavior in Game.instance.model.GetBloon("Lych1").behaviors) Log(behavior.GetIl2CppType().Name);
```

## Your own models

By default CBC makes ten models from the host's, with your health and speed: `MyBoss1` to `MyBoss5` and `MyBossElite1` to
`MyBossElite5`. To change them, override `CreateModels` and change what the base gives:

```csharp
protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
{
    foreach (var model in base.CreateModels(gameModel))
    {
        model.leakDamage = 1000;
        yield return model;
    }
}
```

You can also override `AddToGameModel` and make the models yourself, adding each with `AddModel`. Then you must make all
ten: tiers 6 to 10 of a long game are copies of your tier 5 (normal or Elite) with more health, and a missing model cuts
the game short. `HostModelId(elite, tier)` is the id of the host's model to copy from, `ModelId(elite, tier)` yours.

The models are made when a game model is, for every boss CBC has added, not only in games with your boss. The setup's own
changes (health, speed, skulls) come on top. If `AddToGameModel` throws, your boss can't be played until it works.
Because it runs on the game's own model, only add models there. What a match with your boss is to change, such as a
tower or a rule, goes in `ChangeMatchModel`, which gets that match's own copy:

```csharp
public override void ChangeMatchModel(BossModelContext context) =>
    context.GameModel.GetTowerFromId("DartMonkey").range += 10;
```

To change many towers, `context.Towers(where)` gives the match's towers (every upgrade) that pass a test, and
`context.DamagingProjectiles(tower)` the projectiles of one that do damage. `AddDamageModifierForTag(where, name, tag,
multiplier)` makes those towers do `multiplier` times their damage to bloons with `tag`, on every projectile that does
damage, and does nothing for a projectile that has a modifier of that `name` already, so it is safe to call twice.
Start `name` with your `BossName`; `tag` is one your boss's models carry. It returns how many projectiles it changed,
and `HasDamageModifier(tower, name)` asks. Since CBC 2.18.0: set `MinCbcVersion`. In CBC 2.18.0 it did nothing for a
projectile without a damage modifier of its own (#532): a boss mod that runs on that version also sets
`hasDamageModifiers = true` on the projectiles.

```csharp
// Acid does double to this boss: its bloons carry the tag "MyBoss"
public override void ChangeMatchModel(BossModelContext context) =>
    context.AddDamageModifierForTag(tower => tower.baseId == "MortarMonkey", "MyBossAcid", "MyBoss", 2f);
```

**The parts of a model that take several fields** are done whole by `BossModels` (CBC 2.19.0: set `MinCbcVersion`):

| | |
|---|---|
| `Copy(gameModel, from, id)` | A copy of one of the game's bloons with an id of your own, in all three fields the game reads it from |
| `SetSpeed(model, speed)` | The speed, in both fields |
| `Tint(model, color)` | A colour on a minion's own picture, to tell it from the round's bloons |
| `AddTag(model, tag)` | A tag, such as the one `AddDamageModifierForTag` looks for |
| `SetSkulls(model, gameModel, shares, invulnerableSeconds)` | Skulls at your shares of its health in place of the host's. The boss stops at each and can't be hurt for that long. |
| `RemoveHostAbilities(model)` | Takes away what the host does by itself: its skulls, timers, zones and immunities. It walks, can be hurt, and looks and sounds as before. |
| `SoundLike(model, gameModel, bloon)` | It pops, is hit and arrives with another bloon's effects and sounds, such as a `"Zomg"`'s |
| `CopyBehaviors<T>(to, from)` | Another model's behaviours of one type |
| `SetProperties(model, properties, camo)` | A boss that is lead, purple or camo (CBC 2.20.0) |
| `LendAbility(model, gameModel, ability, tier, elite, healthShare)` | Vortex's stun, Phayze's shield or Dreadbloon's armour at each of its skulls (CBC 2.20.0) |
| `CopyBoss(gameModel, from, id, health, size)` | A small copy of a boss to send in, that isn't a tier (CBC 2.20.0) |

```csharp
// Nothing of the host's but its looks, and four skulls where it can't be hurt for 3 seconds
protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
{
    foreach (var model in base.CreateModels(gameModel))
    {
        BossModels.RemoveHostAbilities(model);
        BossModels.SetSkulls(model, gameModel, [0.8f, 0.6f, 0.4f, 0.2f], 3);
        yield return model;
    }
}
```

A boss whose skulls don't stop it, with `invulnerableSeconds` 0, goes past several of them with one big hit; `OnSkull` is called
for each all the same.

**Lead, purple and camo** (CBC 2.20.0). `BossModels.SetProperties(model, BloonProperties.Lead | BloonProperties.Purple)` makes the boss
immune to what a Lead and a Purple Bloon are immune to, and nothing else: it takes the place of what the host has, and Dreadbloon is lead
and Blastapopoulos purple. `camo: true` makes it camo. It is part of the model, so each tier can have its own, tiers 6 to 10 have
tier 5's, and a retry or a continued game changes nothing. A setup can leave the player without any tower that hurts the boss, such as
one with only Dart Monkeys: `SetupProblem` is where to refuse it.

**An ability of another boss** (CBC 2.20.0). `BossModels.LendAbility` gives the boss one of three abilities, which the game then does by itself
at each of the boss's own skulls:

| `HostAbility` | |
|---|---|
| `VortexStun` | The towers near it are stunned and can't be sold |
| `PhayzeShield` | A shield from its arrival, and a new one at each skull. Any tower can break it: that Phayze is camo behind it doesn't come with it, but `SetProperties` can make the boss camo all the time. |
| `DreadbloonArmour` | Armour, and one class of towers that does nothing to the boss, from its arrival; new armour and the next class at each skull. The class lasts until then, also when the armour is broken, so a player with that class only can't get on: see `SetupProblem`. It comes without the rock bloons. |

The owner's shield and armour are made for the owner's health, and can be more than all of yours. `healthShare: 0.1f` makes it a
tenth of your model's. Call it after `RemoveHostAbilities`; `SetSkulls` can come before or after. A boss with no skulls gets the owner's, at
75, 50 and 25 %. For a stun or a shield with a time and a look of your own, `Freeze` and `AddShield` in a hook give you more to say.

```csharp
// Nothing of the host's, camo from tier 3, and Vortex's stun at three skulls
protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
{
    foreach (var model in base.CreateModels(gameModel))
    {
        var tier = model.id[^1] - '0';
        BossModels.RemoveHostAbilities(model);
        BossModels.SetSkulls(model, gameModel, [0.75f, 0.5f, 0.25f], 2);
        BossModels.LendAbility(model, gameModel, HostAbility.VortexStun, tier);
        BossModels.SetProperties(model, BloonProperties.None, camo: tier >= 3);
        yield return model;
    }
}
```

## Minions

A bloon of your own is a model with an id of its own. Add it in `AddToGameModel`, send it in from a hook, and list its id
in `OwnedBloonIds`:

```csharp
private const string Minion = "MyBossMinion";

public override int AddToGameModel(GameModel gameModel)
{
    var added = base.AddToGameModel(gameModel);
    if (gameModel.DoesBloonExist(Minion)) return added;

    var minion = gameModel.GetBloon("Ceramic").Clone().Cast<BloonModel>();
    minion.id = minion.name = minion._name = Minion;
    minion.maxHealth = 50;
    return added + AddModel(gameModel, minion);
}

public override IReadOnlyCollection<string> OwnedBloonIds => [Minion];

public override void OnSpawn(BossTierContext context) => InGame.instance.SpawnBloons(Minion, 5, 20);

public override bool OnOwnedBloonLeaked(OwnedBloonContext context)
{
    InGame.instance.AddCash(-100);
    return true;
}
```

- CBC doesn't dress an owned bloon in the host's boss skin.
- When one leaks, `OnOwnedBloonLeaked` is called. Return true when you dealt with it: the player then loses no lives.
- `OwnedBloonIds` is read once, when the match starts. List every id the boss may ever send in.
- An owned id takes every bloon that has it, the rounds' too: never list a game bloon, and start your ids with your boss's
  name, so no other mod has the same one. With All Camo, All Regrow or All Fortified your boss models' spawn behaviours
  send the variant (such as `MyBossMinionFortified`) if your mod added it, so list that too.
- A model's id is in three fields the game reads in different places (`id`, `name` and `_name`): set all three, as above,
  or make the copy with `BossModels.Copy(gameModel, "Ceramic", Minion)` (CBC 2.19.0).
- `OnOwnedBloonPopped` is called for each that is popped, and `context.OwnedBloons()` gives the ones on the map now (CBC 2.19.0).
- `SpawnBloons(id, count, spacing)` sends `count` bloons from the start of the track, `spacing` simulation frames apart
  (60 frames a second).
- `context.SpawnOwned(id, count, spacing, offset)` (tick, tier and skull contexts) puts them on the track next to the boss
  instead: the first `offset` from it (negative behind it, nearer the start; positive ahead) and each next one `spacing`
  further on. These are distances along the track, not frames. They go down the boss's own path and are kept on the track:
  one that would be past the exit is put just before it, and leaks a moment later. At most 100 a call, and the id must be in
  your `OwnedBloonIds`: another is refused and the log says so once. It returns how many were spawned. Since CBC 2.18.0,
  but on most maps that version puts them too far ahead: set `MinCbcVersion` to 2.19.0.

```csharp
// Five minions just behind the boss at each skull
public override void OnSkull(BossSkullContext context) => context.SpawnOwned(Minion, 5, 10, -30);
```

**A boss that calls another** (CBC 2.20.0). `BossModels.CopyBoss` makes a minion of one of the game's bosses, all but Diamondback. It uses its own abilities, but
it isn't a tier: it has no health bar, and popping it beats nothing. It has the health and the
size you say, and costs 100 lives if it leaks, unless `OnOwnedBloonLeaked` deals with it. Like a boss of the game, it can't be hurt for
the first seconds and for a moment at its skulls; like any other bloon, it keeps the round from ending while it is on the map, so after the last tier the match is won first when it is gone. A whole recipe is
[Call another boss](boss-recipes.md#call-another-boss).

## Hooks

All are optional. They are called only in a match whose setup has your boss, except where the table says otherwise. Each
gets one context object, which CBC reuses: read it during the call, and don't keep it. An exception is logged once and
stops neither the match nor other bosses. `OnTick` or `OnUpdate` that throws 60 frames in a row isn't called again in
that match. You need no Harmony patch, and **don't patch the game's damage: it crashes**.

| Hook | When |
|---|---|
| `ChangeMatchModel(BossModelContext)` | The match's game model is made: change towers or rules for this match only. Not again on a restart. |
| `ChangeExtraTier(BossExtraTierContext)` | CBC has made tier 6 to 10 of your boss from its tier 5: change `context.Model` for that tier, from `context.StepsAbove5` (CBC 2.18.0). `AmplifiesExtraTiers => false` turns off CBC's own stronger abilities. |
| `OnMatchStart(BossMatchContext)` | A match starts or restarts. Forget what the last one left, then read `ResumedState`. |
| `OnRoundStart(BossMatchContext)` | A round begins, with your boss on the map or not: `context.Round` and `context.OwnBoss` say. After `OnSpawn` when a tier comes with it, and again when the round is played again after a retry. Since CBC 2.19.0: set `MinCbcVersion`. |
| `OnTick(BossTickContext)` | Every simulation frame, whichever boss is on the map. `OwnBoss` and `Tier` say whether yours is; `HealthLost` is what it lost since the last frame. |
| `OnSpawn(BossTierContext)` | A tier of your boss arrived. Not for a continued game with the boss already on the map: let `OnTick` handle that. |
| `OnTierDefeated(BossTierContext)` | A tier was beaten. |
| `OnLeak(BossTierContext)` | A tier left the map with health left: a leak, not a defeat. |
| `OnSkull(BossSkullContext)` | A tier of your boss lost enough health to go past a skull. CBC finds it from the boss's health each frame (no damage patch), and a hit past several skulls calls it once for each, in order. `Skull` counts from 1, `Skulls` is how many the setup gave this tier (the Boss Creator can change them), `Threshold` is its share of health and `IsLast` is the last one. Not called for skulls the boss was already past when CBC first saw it, as in a continued game. Since CBC 2.18.0: set `MinCbcVersion`. |
| `OnOwnedBloonLeaked(OwnedBloonContext)` | A bloon in `OwnedBloonIds` leaked. |
| `OnOwnedBloonPopped(OwnedBloonContext)` | A bloon in `OwnedBloonIds` was popped and is off the map. Not for one that your mod or a test took away with `Destroy()`. Since CBC 2.19.0: set `MinCbcVersion`. |
| `SaveState(BossMatchContext)` | CBC saves the round: at the end of every round but the one that wins the game, and as the first round played starts. Return what you need back after a retry or in a continued game, at most `CbcApi.MaxBossStateLength` characters: a longer one isn't saved, the log says so once, and `ResumedState` is null after it. Retry Last Round and Continue go back to the last of these saves, so `ResumedState` is what you returned then; restarting from the checkpoint goes back to the save of the round the tier on the map arrived on. |
| `OnMatchEnd(BossMatchContext)` | The match is over: called as the next match starts, before its `ChangeMatchModel` and `OnMatchStart` (also on a restart or a retry), or at the main menu. After a defeat it waits for one of those, and it never comes when the game is closed. |
| `OnUpdate(BossFrameContext)` | Every frame of the game's update, for visuals. Return true while you have something left to put away; you then get frames after the match too, with `InMatch` false, for at most 30 seconds. |
| `ShowMapLook(BossMapContext)` | Put your look on the map and switch off `context.Effects`, then return true. Called about twice a second while your boss is shown, so check what is already there. You don't need to switch the effects back on: CBC does that when a game boss is shown again. |
| `HideMapLook()` | Take your look away. Called for every boss that isn't the one the map shows, **also in matches without your boss**, so it must be safe when there is nothing to remove. Also called at the main menu, when the map is gone, and when your boss is still busy 30 seconds after its match. |
| `OnMainMenu()` | The main menu is up, for every added boss. |
| `OnDefeatScreen`, `OnVictoryScreen` | The end screen shows your boss, with its name and portrait on it already. The context has `Screen` (the screen's object), `Icon` (the boss's picture on it) and `Elite`. |

A match can have several mod bosses, one tier at a time on the map. `OwnBoss`, `Tier` and `Elite` in `OnTick`, and
`Tier` and `Elite` in `OnUpdate`, say whether yours is there. Show a panel of your own only then, so it doesn't cover
another boss's.

The hooks are called for the bosses that play a tier of the match: a setup's boss that every tier replaces with another
gets none. `context.Setup` tells you about the game in every hook from `ChangeMatchModel` to `OnMatchEnd`, and in `OnUpdate` while
`InMatch` is true (it is null after the match); `ShowMapLook` and the end screens have none. It has `Tiers`, `IsChimps`, `Uses(boss)`, `BossOf(tier)`, `IsElite(tier)`
and `IsRandom(tier)`. `CbcApi.NameOf(boss)`, `CbcApi.IsModBoss(boss)` and `CbcApi.HostOf(boss)` tell the bosses of a mixed setup apart. Custom
games are never co-op, and never ranked.

**Towers near the boss.** `context.TowersNear(boss, radius)` (or `TowersNear(x, y, radius)`) gives the towers within a
distance, and `Freeze(tower, seconds)` and `LockSelling(tower, seconds)` put an effect on one for a time. In CBC 2.18.0 they
are only on `BossTickContext` and `BossSkullContext`, since 2.19.0 on every context. `TowersNear` also gives the towers that other towers make, such as an
Engineer's sentries: each is a tower of its own at its own place, so sentries within the distance are included even when
their Engineer isn't. Freezing them too may be just what your boss wants, but one that counts the towers it hits, or tells
the player how many it froze, counts the sentries as well. `TowersNear(boss, radius, includeSubTowers: false)` (also with
`x, y`) leaves them out; it is new in CBC 2.19.0. CBC keeps track of the effects: it puts each tower back when
its time is up and all of them when the match ends, so a boss that forgets can't leave a tower frozen (and an effect
still on when a round ends does not carry over Retry Last Round or Continue: apply it again from a hook), and doing it
again to a tower that is frozen only makes it last longer. `IsFrozen` and `IsSellingLocked` ask. The seconds are counted
in simulation frames, like `BossTimer`. Since CBC 2.18.0, and 2.19.0 for `includeSubTowers`: set `MinCbcVersion`.

```csharp
public override void OnSkull(BossSkullContext context)
{
    // The towers near the boss stop for 5 seconds at each skull
    foreach (var tower in context.TowersNear(context.Bloon, 400)) context.Freeze(tower, 5);
}
```

**Letting towers go early.** `Unfreeze(tower)` and `UnlockSelling(tower)` end an effect before its time is up: the tower
attacks, or can be sold, from that same frame. `ReleaseTowers()` ends all of them at once, such as when the boss is beaten. A boss
ends only what it has put on itself: a tower that another boss of the match has frozen too stays frozen until that boss
lets go or its time is up. Since CBC 2.19.0: set `MinCbcVersion`.

```csharp
// Its hold on the towers ends with it
public override void OnTierDefeated(BossTierContext context) => context.ReleaseTowers();
```

**Random that survives a retry.** A `System.Random` of your own starts over, or stands somewhere else, after Retry Last
Round or a continued game, so the boss would act differently the second time. `context.Seed` (in `OnMatchStart`,
`OnTick`, `OnSpawn`, `OnTierDefeated` and `OnLeak`) is the same in a match and its retries and continued games, and another
for each boss of a match. `context.RandomAt(position, stream)` gives a generator that is the same for the same seed,
position and stream:

<!-- snippet: BossSkullContext context -->
```csharp
// The same minion count each time tier 3 attacks for the second time, also after a retry
var count = context.RandomAt(position: context.Tier * 100 + attackNumber).Next(3, 8);
```

Choose a `position` that doesn't depend on what happened since the saved round: the tier, the round, or the number of
the attack within the tier. Not the frame, and not how many draws you have made. `stream` tells draws for different things
at the same position apart. Since CBC 2.18.0: set `MinCbcVersion` when you use it.

**Timing in seconds.** The simulation runs 60 frames to a second, also in fast forward, so a boss that counts
frames plays out the same at any speed. `BossTimer` does the counting: give it `context.Frame` from `OnTick`.

```csharp
private readonly BossTimer toll = new();

public override void OnTick(BossTickContext context)
{
    if (context.OwnBoss == null) return;
    if (toll.Every(context.Frame, 6)) TakeCash();       // every 6 seconds; the first call starts it
}
```

`Start(frame, seconds)` and `Stop()`; `Fire(frame)` is true once when the time is up, `IsDue(frame)` stays true;
`Every(frame, seconds)` goes off again and again (once, not a burst, after a pause); `SecondsLeft(frame)` says how long is
left. A timer is a field of yours and isn't saved: after a retry it is as new. To carry one over, return its
`SecondsLeft(context.Frame)` from `SaveState`, and keep what `ResumedState` gave in `OnMatchStart` to `Start` the timer
with it in the first `OnTick`, which has the frame in the simulation. The match, tier and skull contexts and the owned
bloon's have `Frame` too (the simulation's frame, the same count), so a timer can be started or read from `OnSkull`,
`SaveState` and the rest. `BossTimer.Frames(seconds)` and `BossTimer.FramesPerSecond` are there for the rest. Since CBC 2.18.0: set `MinCbcVersion` when you use it.

**Time in `OnUpdate`.** `OnUpdate` comes once for each frame the game draws, outside the simulation, so its visuals go by
Unity's clock, `UnityEngine.Time`. Fast forward sets `Time.timeScale`, and `Time.deltaTime` already has it in it:

- `Time.deltaTime` as it is, with nothing multiplied in, for an animation that follows the game's speed. Multiplied by
  `Time.timeScale` as well, it plays at the speed squared: at the tests' 10 times fast forward, 100 times as fast as at
  normal speed instead of 10. At normal speed the two are the same, so it is easy to miss.
- `Time.unscaledDeltaTime` for what should run at the same pace at any speed. It also runs while the game is paused.
- `Time.timeScale` is 0 while the game is paused and after a defeat, so an effect then needs the unscaled time.

**The boss's display is shared.** The game keeps a boss's display, the object it draws the boss with, and gives it to
the next boss that uses the same one. Whatever your mod changes on it, such as the scale or place of a part or a renderer
it hides, the next boss gets too, unless you put it back when your boss leaves the map; CBC can't do that for you, as it
doesn't know what you changed. Tiers 6 to 10 are made from tier 5, so in Advanced Mode a mod boss at tier 5 and its host
boss at tier 6 share a display: test that case, and watch for a while. In one test the host boss at tier 6 had its own
size 2 seconds after it arrived and the mod boss's change 9 seconds after. In that test the next match had a new display,
but don't count on it.

**An effect where the boss was.** Start a death or escape effect from `OnTierDefeated` or `OnLeak`: while they run, the
boss's display is still where it was last seen. Right after, the game takes the display away, far off the map, so in the
next `OnUpdate` it is too late, and an effect placed by it then plays where nobody sees it. Read the position in the hook,
and put the effect on `BossScreen.MapRoot()`, not on the display:

```csharp
using BTD_Mod_Helper.Extensions;
using UnityEngine;

private void EndEffect(BossTierContext context)
{
    if (context.Bloon.GetUnityDisplayNode() is not { } display) return;
    var effect = new GameObject("MyBossEnd");        // your own effect
    effect.transform.SetParent(BossScreen.MapRoot(), true);
    effect.transform.position = display.transform.position;
}

public override void OnTierDefeated(BossTierContext context) => EndEffect(context);

public override void OnLeak(BossTierContext context) => EndEffect(context);
```

After a leak the match is over and `Time.timeScale` is 0, so the effect needs unscaled time there. The displays of the
bloons your boss owns are taken away in the same way, before `OnOwnedBloonPopped`: remember where it was in `OnUpdate` while
it is alive.

**Hits.** There is no damage hook, so CBC adds up the health your boss loses each frame for you. In `OnTick`:
`HealthLost` (this frame), `HealthLostShare` (it as a share of `MaxHealth`, like 0.05), `HealthShare`,
`DamageInLast(seconds)` (the health lost in the last few seconds, at most 60), `DamageShareInLast(seconds)` and
`BiggestHitInLast(seconds)` (the most lost in one frame). They are for `OwnBoss` and forgotten when it leaves the map and
after a retry. Since CBC 2.18.0: set `MinCbcVersion`.

<!-- snippet: BossTickContext context -->
```csharp
// "A big hit sends it ahead": 10% of its health within 2 seconds
if (context.DamageShareInLast(2) >= 0.10f) Dash(context.OwnBoss!);
```

**How far to the exit.** `context.Dash(60)` moves the boss that far along its path at once, and never closer than 20 to the
exit, or what you say as `stopBefore`. `context.DistanceToExit` is how much further it can go before it leaks, in the same units as
`DistanceTraveled`, for a boss that moves itself with `SetPath`: on most maps a boss leaks before `path.Length`, up to 160 units
before, and a boss that leaks loses the match. The boss walks on by itself too, so stop some way before. Since CBC 2.19.0: set
`MinCbcVersion`.

**The simulation, from any hook.** `Manager`, `Sim` (the match's simulation: towers, bloons, cash and lives) and
`CurrentBoss` (the boss on the map, whichever boss it is) are on the match, tick, tier and skull contexts, and `Manager`,
`Sim` and `CurrentBoss` on the leak context too, so you needn't go through `InGame.instance`. They are null when the
match has no boss manager. Since CBC 2.18.0: set `MinCbcVersion`.

**The round.** `Round` is on the match, tick, tier and skull contexts: the round as the game shows it, 1 for the first, or 0
when it can't be told. Since CBC 2.18.0: set `MinCbcVersion`. Since CBC 2.19.0, `OnRoundStart` is called when a round begins, also
between two tiers:

```csharp
// It charges for every round it isn't there, and says what comes
public override void OnRoundStart(BossMatchContext context)
{
    if (context.OwnBoss != null) return;
    if (context.TakeCash(50) > 0) context.Announce("The toll is paid");
}
```

**A message on the screen.** `context.Announce(text, seconds)` (match, tick, tier and skull contexts) puts one line at the top
of the screen, faded in and out, for 1 to 10 seconds (3 by default). One shows at a time and the next comes after it, at most
5 wait, and a text that is the same as the one shown or the last waiting is ignored, so it is safe to call every frame. Give
it the text in the player's language; CBC shapes it, so Arabic reads the right way, and a long text is cut at 120 characters
(never in the middle of an emoji or a rich text tag). The seconds are real time while the game plays; a paused game doesn't use them up.
Since CBC 2.18.0: set `MinCbcVersion`.

```csharp
private static readonly string Wrath = ModContent.Localize<ModMain>("MyBossWrath", "The boss freezes your towers!");

public override void OnSkull(BossSkullContext context) => context.Announce(Wrath.Localize());
```

**The order of a match.** `ChangeMatchModel`, then `OnMatchStart`, then `OnTick` every frame (with `OnUpdate` every frame
the game draws) until the match ends. In between come `OnRoundStart` for each round, `OnSpawn` when a tier of yours arrives, `OnTierDefeated` or `OnLeak`
when it goes, `OnOwnedBloonLeaked` for your bloons, and `SaveState` at the end of every round (and as the first round
starts). `OnMatchEnd` ends it as the next match starts, before that match's `OnMatchStart` (also when the player
restarts or retries), or at the main menu; never when the game is closed, so don't keep anything for it. Set the environment variable
`CBC_TRACE_HOOKS=1` and the log says when each hook of each boss is first called in a match. With `CBC_TRACE_HOOKS=2` it also
times the hooks and logs a line per boss every 10 seconds of the match: the tier on the map, each hook's calls and average
time in microseconds, and the last state `SaveState` gave (cut at 80 characters). Since CBC 2.18.0.

## What a boss can do to the match

Every hook of a match hands you a context, and they all extend `BossContext`: what is below works the same in `OnTick`, `OnSkull`,
`OnSpawn`, `OnOwnedBloonLeaked` and the rest, so a method of your own can take a `BossContext` and be called from any of
them. All of it is new in CBC 2.19.0, except what the paragraphs above date to 2.18.0 and what says 2.20.0: set `MinCbcVersion` to the
newest you use, such as `"2.19.0"`.

| About | Members |
|---|---|
| The match | `Boss`, `Setup`, `Manager`, `Sim`, `Round`, `Frame`, `Seed`, `RandomAt(position, stream)`, `BossHealthSetting`, `BossSpeedSetting` |
| The boss | `OwnBoss`, `Tier`, `Elite`, `IsAlive`, `Health`, `MaxHealth`, `HealthShare`, `Heal(amount)` |
| Its shield | `AddShield(amount)`, `AddShield(amount, seconds)`, `DrainShield(amount)`, `RemoveShield()`, `Shield`, `MaxShield`, `ShieldSecondsLeft`; in `OnTick` also `ShieldBroken` |
| Its movement | `SetSpeed(multiplier, seconds)`, `ResetSpeed()`, `SpeedMultiplier`, `Dash(distance, stopBefore)`, `DistanceToExit` |
| Its safety | `MakeInvulnerable(seconds)`, `EndInvulnerable()`, `IsInvulnerable` |
| A class of towers (CBC 2.20.0) | `MakeImmune(towers, seconds)`, `EndImmune()`, `ImmuneTo`, `ImmuneSecondsLeft`, `HardestHittingClass`, `DamageFrom(classes)`, `SecondsSinceSkull` |
| Towers | `TowersNear(...)`, `AllTowers(includeSubTowers)`, `Freeze`, `LockSelling`, `LockUpgrades`, `LockAbilities`, `SlowTower(tower, speed, seconds)`, the `Un...` of each, `ReleaseTowers()`, `IsFrozen`, `FreezeSecondsLeft(tower)`, `IsSellingLocked`, `DestroyTower(tower, payBack)` |
| Bloons | `SpawnOwned(...)`, `OwnedBloons()`, `OwnedBloons(id)`, `BloonsNear(boss, radius)`, `BloonsNear(x, y, radius)`, `SetBloonSpeed(bloon, multiplier, seconds)` |
| The player | `Cash`, `TakeCash(amount)`, `GiveCash(amount)`, `Lives`, `TakeLives(amount)` |
| The screen | `Announce(text, seconds)`, `ShowText(text, tower)`, `ShowRing(x, y, radius, seconds, color)`, `HideRings()`, `MarkTower(tower, icon, seconds, color)`, `UnmarkTower(tower)`, `ShowEffect("BombShooter", "Contact", x, y)`, `GlowScreen(color, seconds)`, `EndGlow()`, `Panel`, `ShieldBar` |
| Sounds and music | `PlaySound("IceMonkey", "Freeze")`, `PlaySound(clip)`, `ChangeMusic(track)` |
| Later | `After(seconds, action)` |

What has a time is counted in simulation frames. CBC takes it back when the time is up, when the tier is over and when the
match ends; it doesn't carry over Retry Last Round or Continue. A shield without a time is the exception: it is the boss's
until it is broken, and a continued game has it back. Everything is safe to call without a boss on the map, and then does
nothing and says so in what it returns.

**A shield.** The amount is in the same measure as `MaxHealth`, so a share of the boss is the same in every setup, whatever
its Boss Health is. Multiply a number that has nothing to do with `MaxHealth`, such as a point of shield for every dollar it takes, by
`BossHealthSetting`. Hits take the shield first. The hit that breaks it does no more than that: what was left of the hit
doesn't go on to the boss's health. `ShieldBroken` in `OnTick`, or the ability `WhenShieldBroken`, tells when it is broken, and
not when its time is over. `DrainShield` is for one that melts: called every frame with less than 1, it adds up. CBC shows the bar under the health bar
by itself; `context.ShieldBar` has its `Color` and `Icon`, how long before the end it starts to blink (`BlinkSeconds`), and
`Visible` for a boss that shows it in another way.

```csharp
// A tenth of its health on top at each skull, gone after 12 seconds if the towers don't break it first
public override void OnSkull(BossSkullContext context) => context.AddShield(context.MaxHealth * 0.1f, 12);
```

**Immune to a class of towers** (CBC 2.20.0). `MakeImmune(TowerSet.Magic, 20)`: Magic towers do nothing to the boss for 20 seconds, and the game
itself shows it. It is one class at a time, as the game has no more: a new call takes the place of the one before, and while it lasts, of
the one Dreadbloon's armour has, which comes back after. It has a time like all the rest, so it is gone after a retry and in a continued game. Always give it
an end that a player with towers of that class only can wait for. Heroes and powers have no class, and a paragon still does a part of
its damage.

`HardestHittingClass` is the class that has done the most damage since the boss's last skull, or since it arrived, and
`SecondsSinceSkull` how long that is. At a skull, both are about the time before it. The damage is what the game counts for each tower, with
what it did to the other bloons in it. [Learn from the towers that hurt it](boss-recipes.md#learn-from-the-towers-that-hurt-it) puts them together.

**A boss that is beaten is still there.** It lies dying on the map for some seconds, with 0 health, before `OnTierDefeated`.
In `OnTick`, ask `context.IsAlive` rather than whether `OwnBoss` is null before it attacks, or it goes on after its death.

**Slower and locked towers.** `SlowTower(tower, 0.5f, 5)` halves how often it attacks, on top of its upgrades and buffs, also
for a paragon. `LockUpgrades` and `LockAbilities` stop the player from upgrading it and from using its abilities while it goes
on attacking. The rules are `Freeze`'s: a boss ends only its own, and `ReleaseTowers()` ends them all.

**The player's cash.** `TakeCash` takes at most what there is and returns how much it was; `GiveCash` gives exactly as much as you
say. Neither the setup's income settings nor Double Cash change them. Both are in whole dollars. `TakeLives` costs lives as a leak
does, and the game is lost at none: `context.TakeLives(Math.Min(10, context.Lives - 1))` never does that.

**A panel.** `context.Panel` is a small panel of your boss's under its health bar: an icon, a line of text, a gauge, a row
of pips, and a line about the tower the player has selected. Set what you use, from any hook; CBC draws it, keeps it clear of
the shield bar and of other bosses' panels on every screen size, and shapes the text for Arabic. It is off until you set
`Visible`, and new in each match. While `TowerText` is set, it is asked every frame a tower is selected: return null for a
tower there is nothing to say about.

```csharp
public override void OnMatchStart(BossMatchContext context)
{
    context.Panel.TowerText = (boss, tower) => boss.IsFrozen(tower) ? "Frozen" : null;
}

public override void OnTick(BossTickContext context)
{
    context.Panel.Visible = context.IsAlive;
    context.Panel.Text = $"{context.OwnedBloons().Count} minions";
    context.Panel.Gauge = context.HealthShare;
    context.Panel.GaugeMark = 0.25f;                       // where it gets angry
}
```

**A text on the map.** `context.ShowText("-$500", tower)` shows a short text that rises from a tower, a bloon or a point for
about a second, with the game's own effect. `Announce` is for what everyone should read.

**A warning on the map.** `ShowRing` draws a ring where an attack will hit, at a point, round a tower, or round the boss and
following it. A disc grows in it and reaches the edge when the time is up. The radius is the one `TowersNear` measures, so what
is inside the ring is what the attack hits. `After` does something when that time has gone, and is dropped if the boss is
beaten before that, like the ring:

```csharp
private static void Slam(BossContext boss)
{
    var (x, y) = (boss.OwnBoss!.Position.X, boss.OwnBoss.Position.Y);
    boss.ShowRing(x, y, 50, 1.5f, new Color(1, 0.3f, 0.2f));
    boss.After(1.5f, now =>
    {
        foreach (var tower in now.TowersNear(x, y, 50)) now.Freeze(tower, 3);
    });
}
```

The action gets a context of its own: use that one (`now`), as the one of the hook is used again for the next call.

**A mark on a tower.** A tower that is frozen or slowed looks like any other. `MarkTower` shows that your boss has done something to it: an
icon over it, with a ring that runs out with the time, and the tower's outline and paint in the colour you give:

```csharp
private static void Chill(BossContext boss, Tower tower)
{
    if (boss.Freeze(tower, 4)) boss.MarkTower(tower, VanillaSprites.IceMonkeyIcon, 4, new Color(0.35f, 0.8f, 1));
}
```

A new call for a tower takes the place of the one before. The mark goes when the time is up, when the tower is sold and when the boss is gone.
`UnmarkTower` takes it off before that, and `ReleaseTowers` lets go of all the towers and takes off all the marks.

**A sound.** `context.PlaySound("IceMonkey", "Freeze")` plays one of the game's own sounds, named by the tower or bloon that makes
it and how the sound's name begins. If several fit, one is picked each time. `boss sounds IceMonkey` in the console lists the names,
and `boss sounds IceMonkey Freeze` plays one. For a sound file of your mod's own, give it `GetAudioClipReference<ModMain>("Name")`.

**Music.** Put `MyBossTheme.ogg` in your project (`.wav`, `.mp3` and `.flac` do as well), and name it without the ending. It takes the
place of the host's music while a tier is on the map, is played again when it is over, and heeds the player's volume. Null keeps the host's.
`ChangeMusic` changes it along the way, until the tier is over:

```csharp
public override string? Music(int tier, bool elite) => tier == 5 ? "MyBossFinale" : "MyBossTheme";

public override void OnMatchStart(BossMatchContext context) =>
    context.Abilities.BelowHealth(0.25f, boss => boss.ChangeMusic("MyBossRage"));
```

Only use music you may share: your mod's file has it in it.

**An effect.** `context.ShowEffect("BombShooter", "Contact", x, y)` shows one of the game's own explosions and flashes, at a
point, a tower or a bloon, and as big as you say. It is found like a sound: `boss effects BombShooter` in the console lists the
names, and `boss effects BombShooter Contact` shows one in the middle of the map. Most have no name in the game, and are called
after when the tower shows them. A player who has turned effects down in the game's settings sees less of it, or nothing.

**A glow round the screen.** `context.GlowScreen(new Color(1, 0.2f, 0.1f, 0.6f), 5)` lets a colour come in from the edges of the map,
behind the buttons, for the time something big lasts. It fades in and out, so it isn't a flash. `EndGlow()` ends it early.

**Skulls that are skipped.** The Ice Monkey and Sniper Monkey paragons make a boss skip what it does at its next skull. `OnSkull`
is called all the same: this is about what the boss's model does there, such as not being hurt for a moment.
`public override bool IgnoresSkullSkips => true;` makes your boss do that too, and the boss bar doesn't promise the skip. `IgnoresSlows` does the same for the slow of
the Ice Monkey paragon, the only one the game's bosses heed.

**A hook that does several things.** What throws stops the rest of the hook. `Guard("panel", () => ...)` around a part of it logs
what that part fails at, once, and lets the rest go on.

### Abilities, said once

Timers and flags in `OnTick` can be left to CBC: say in `OnMatchStart` what the boss does and when. The times start
over with each tier, so there is nothing to reset, and no ability runs while the boss lies dying.

```csharp
private const string Minion = "MyBossMinion";

public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .OnArrival(boss => boss.Announce("Here it comes"))
    .AtEachSkull(boss => boss.SpawnOwned(Minion, 5, 10, -30))
    .AtLastSkull(boss => boss.SetSpeed(1.5f, 10))
    .Every(8, Chill)
    .WhenHurt(0.05f, 1, 5, boss => boss.Dash(60))
    .BelowHealth(0.25f, boss => boss.AddShield(boss.MaxHealth * 0.1f));

private static void Chill(BossContext boss)
{
    foreach (var tower in boss.TowersNear(boss.OwnBoss!, 60)) boss.Freeze(tower, 2);
}
```

| When | |
|---|---|
| `OnArrival(action)` | A tier arrives; not for one that is on the map already in a continued game |
| `AtEachSkull`, `AtSkull(number, ...)`, `AtLastSkull` | It goes past a skull |
| `Every(seconds, ...)`, `Every(seconds, first, ...)` | Again and again while a tier is on the map. `Every(boss => boss.Elite ? 6 : 9, ...)` for a time that isn't the same for every tier |
| `EachRound(action)` | A round begins while a tier is on the map; not the round it came in |
| `WhenHurt(share, withinSeconds, cooldownSeconds, ...)` | It lost that share of its health within that time |
| `BelowHealth(share, ...)` | Its health came down to that share, once in a tier |
| `WhenShieldBroken(action)` | Its shield was broken, by hits or by `DrainShield`; not when its time ran out |

One that throws is logged and left out for the rest of the match; the others go on. The hooks are called as well, first. The
times aren't saved: after a retry they start over. An ability that has to remember something keeps it in a field of the boss, with
`SaveState`.

### What a boss remembers, by name

`BossState` makes the text for `SaveState` and reads it back, in the same way in every language of the computer. A value that isn't
there, or was saved by another version of your mod, is the default you ask with:

```csharp
private double stolen;
private readonly BossTimer toll = new();
private BossState saved = new();

public override string? SaveState(BossMatchContext context) =>
    new BossState().Set("stolen", stolen).Set("toll", toll, context.Frame).ToString();

public override void OnMatchStart(BossMatchContext context)
{
    saved = BossState.Read(context.ResumedState);
    stolen = saved.Get("stolen", 0.0);
    toll.Stop();
}

public override void OnTick(BossTickContext context)
{
    if (saved.IsEmpty) return;
    saved.Restart("toll", toll, context.Frame);           // the time it had left
    saved = new BossState();
}
```

## Colours of its own

A boss made from a Lych looks like a Lych. With `BodyColours` it doesn't, and you need neither a model nor a picture (CBC 2.19.0):

```csharp
// From the darkest parts of the host's body to the lightest: two to eight colours
public override IReadOnlyList<string>? BodyColours => ["#12062B", "#7A3CFF", "#F6E9FF"];

public override IReadOnlyList<string>? EliteBodyColours => ["#2B0606", "#FF3C3C", "#FFF1E9"];
```

CBC paints copies of the host's textures by how light each part of them is, so every line and shadow is still there. The host's portrait
and its icon are painted too, unless you give your own. The effects round the body, such as Bloonarius's drops of slime, keep
their colour where the game draws them as particles. Start with a dark, a clear and a light colour, and try it on several hosts: they
differ in how much of the body is dark. Two bosses made from the same host can't be on the map in different colours at the same time:
both get those of the last one to come.

## A body of its own

A boss can have a 3D model of its own, made in Blender or another program that exports glTF (CBC 2.19.0). Build the file into your DLL
and name it:

```xml
<ItemGroup>
    <EmbeddedResource Include="Models\body.glb" />
</ItemGroup>
```

```csharp
public override string? BodyModel => "body.glb";

// How long or how wide it is on the map, whichever is more; 45, about as Bloonarius, if you leave it out
public override float BodyModelSize(bool elite) => elite ? 60 : 50;
```

That is all the code it takes. CBC makes the model at the main menu, hides the host's body, lets the model follow the boss and face
where it goes, and draws it as the game draws its bloons: three bands of light and a dark line round it, so don't model the line. Tiers
6 to 10 get their colours on the line and the light round the boss. The boss's portrait and icon are a picture of the model, unless you
give your own.

**In Blender**

- The front of the model is Blender's front view (-Y), and up is Z. The model's origin goes where the middle of the host's body is.
- A material's **Base Color** is its colour. **Alpha** under 1, with *Render Method: Blended*, makes it see-through, and **Emission** makes it
  as bright from every side, for eyes and flames. A picture as Base Color works too, and is shown as it is, without the bands of light.
- What moves is a part of its own: make each wing an object, and give it the body as its parent (Ctrl+P, *Object*). An Empty can be a
  parent as well. Skeletons (armatures) and shape keys can't be shown, and CBC says so in the log and leaves the boss with its host's body.
- An animation is an **action** on each part it moves, by place, rotation or scale. Blender only exports actions that are on a track: *Push
  Down* in the Action editor. For an animation that moves several parts, give their tracks the same name in the Nonlinear Animation editor.
- Export with *File > Export > glTF 2.0*: format **glTF Binary (.glb)**, under *Data > Mesh* **Apply Modifiers**, and under *Animation* **Merge
  Animation: NLA Track Names**, or `Idle` of two parts becomes `Idle` and `Idle.001`. Leave *Compression* off.

[`TestBoss/Models/make-body.py`](../TestBoss/Models/make-body.py) makes a small model with all of this by a script, if you would rather
read one than click.

**Animations.** Four names are played by CBC, if the model has them:

| Animation | When |
| --- | --- |
| `Idle` | Round and round, all the time |
| `Spawn` | When a tier comes, also after a retry |
| `Skull` | At each skull |
| `Death` | When a tier is beaten, in the place where it was. The boss is gone from the match by then, so it has no hooks. |

Your hooks play the rest: `context.PlayAnimation("Attack")` once, over the one that goes round, and `context.LoopAnimation("Rage")` changes
the one that goes round. `context.ShowBodyPart("Shield", false)` hides a part and all that hangs on it. They answer false when the model
has nothing of that name.

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .Every(8, then =>
    {
        then.PlayAnimation("Attack");
        then.After(0.4f, now => now.TakeLives(10));   // when its jaws close
    })
    .BelowHealth(0.3f, then => then.LoopAnimation("Rage"));
```

**Trying it out.** `boss model MyBoss` in the console tells which parts and animations CBC found, or what is wrong with the file.
`boss model MyBoss "C:\Models\body.glb"` shows the boss with a file from the disk until the game is closed, so you can export, type it again
and look, without a build or a restart; `--elite` is for the Elite boss, and `--reset` takes it back. It works at the main menu only: making a model during a match crashes the game.

What towers put on a boss, such as glue and fire, is still the host's, so choose a host of about the same shape. A model of a few
thousand corners is plenty, as the boss is a few hundred pixels on the screen.

## Pictures, assets and texts

**Load bundles, meshes and textures in `OnMainMenu`, never in a match: loading one during a match crashes the game.**
Keep what you loaded. Reading the text of an embedded file is safe at any time, and `RoundSetJson` must read it itself, as
it is asked for before the main menu.

A file of your own is built into the DLL with a line in the `.csproj` (pictures and `Localization/` files need none), and
`EmbeddedText(file)` of your boss reads it, by the file's name. The log says so when it isn't there, with the files that are.
`OpenEmbedded(file)` gives the stream of one that isn't text. Both are new in CBC 2.19.0: set `MinCbcVersion`.

```xml
<ItemGroup>
    <EmbeddedResource Include="rounds.json" />
</ItemGroup>
```

```csharp
public override string? RoundSetJson => EmbeddedText("rounds.json");
```

A picture is a `.png` in your project, which `btd6.targets` embeds. Give CBC its texture GUID; without one the boss has
its host's picture, in the boss's [own colours](#colours-of-its-own) if it has any. `HudIconSprite(bool elite)` does the same for the small icon on the boss panel.

```csharp
public override string? PortraitSprite(bool elite) => ModContent.GetTextureGUID<ModMain>("Portrait");
```

Your texts are Mod Helper localization keys of your own mod. `ModContent.Localize<ModMain>(key, english)` registers the
English text and returns the full key, which is your mod's name, a dash and the key (`MyBossMod-MyBossWarning`); the
string extension `.Localize()` then gives the text in the player's language. Pass it through `CbcText.Shape` before it goes
on screen, or Arabic comes out backwards:

```csharp
private static readonly string Warning = ModContent.Localize<ModMain>("MyBossWarning", "The boss is angry");

var shown = CbcText.Shape(Warning.Localize());
```

The other languages go in `Localization/<Language>.json` (for example `Norwegian.json`, `Arabic.json`), with the full key:

```json
{
  "MyBossMod-MyBossWarning": "Bossen er sint"
}
```

The English text in the code is the one used when no file has the key, so `Localization/English.json` is optional; the
template has one to copy from for the other languages. If you keep it, keep it the same as the code.

## Trying it out in the game

Mod Helper's console (F8 in the game) has commands that take you straight to what you want to see, without playing up to it
(CBC 2.19.0). They play in a custom game that is kept apart from your own unfinished one:

| Command | |
|---|---|
| `boss list` | The bosses that mods have added, and why one wasn't |
| `boss play MyBoss --tier 3` | A game with that tier on the map at once. Also `--elite`, `--map`, `--cash`, `--lives`, `--health 0.1` and `--speed 0.5` (the match's settings), `--chimps` and `--event-rounds`. |
| `boss spawn 5` | Another tier, in place of the one on the map |
| `boss skull`, `boss skull 2` | The boss hit down to its next skull, or to that one |
| `boss hurt 10` | The boss hit for 10 % of its most health; `boss hurt -10` heals it |
| `boss compare MyBoss` | The health, speed and skulls of its five tiers next to the game's own bosses, for balancing it; `-e` for Elite |
| `boss sounds IceMonkey-Paragon` | The names of a tower's or bloon's sounds, for `PlaySound`; with a name after it, plays that one |
| `boss effects BombShooter` | The same for effects, for `ShowEffect` |
| `boss model MyBoss` | The parts and animations of its `BodyModel`, or what is wrong with it; with a `.glb` file after it, the boss gets that one |
| `boss set MyBoss Share 0.2` | Another value for a number of your boss that is marked `[Tunable]`; without a value, all of them |
| `boss state` | What is on the map, what the boss has on itself, and how often each of its hooks was called and threw |

The game can start with one of them: `BloonsTD6.exe moddingDev --modhelper.run boss play MyBoss --tier=3`. Write the options with
`=` there: MelonLoader doesn't start when the same word is on the command line twice, as in `--tier 1 --health 1`. The template's
[`Play.ps1`](../templates/MyBossMod/Play.ps1) builds the mod and does that:

```powershell
powershell -ExecutionPolicy Bypass -File Play.ps1 -Tier 3 -Elite
```

### Trying out a number

How much should it steal, and how often? Starting the game again for each guess takes a minute. Mark the numbers you are unsure of,
which must be `static` and not `const`:

```csharp
[Tunable] internal static float StealShare = 0.1f;
```

`boss set MyBoss` then lists them, and `boss set MyBoss StealShare 0.2` changes one while you play. What a hook reads counts at once;
what the models are made with, such as its health, from the next match. `--reset` puts back what the code says. Nothing is saved: when it feels right, write
the number in the code. The attribute does nothing in a player's game, and can stay.

## Testing in the game

**Start with the ready-made test.** `BossContractTest` plays a tier of your boss through what boss mods most often get wrong:
its models and rounds, each of its skulls, a round that is retried, a game that is continued, and a victory. It fails when a hook
throws, when `ResumedState` isn't what `SaveState` gave, and when the boss uses something newer than its `MinCbcVersion`. It
takes half a minute, and a class of your own is all of it (CBC 2.19.0):

```csharp
public class MyBossModContractTest : BossContractTest
{
    protected override ModCustomBoss Boss => ModContent.GetInstance<MyBoss>();
}
```

`Elite` and `Tier` choose which tier: give the Elite boss a class of its own.

A test of your own extends `BossModTest`, like [the template's](../templates/MyBossMod/Tests/MyBossModGameTest.cs). It starts from the
main menu and never touches the player's saved files. When it fails, the player's files, the language and the speed are
put back all the same, and the popups it left open are closed, so the next test starts clean. What it has:

| Helper | What it does |
|---|---|
| `StartBossGame(setup, change)` | Starts a custom game with the boss and waits for it. `change` changes the challenge first (cash, the bloons' health). A setup Play would refuse fails the test, unless `IgnoreProblem` is set. |
| `SetupProblemOf(setup)` | What Play would say about the setup, from your `SetupProblem` too, or null. |
| `StartRound()`, `WaitForTier(tier)` | Start the next round; play rounds at fast forward until that tier is on the map. |
| `BossOnMap`, `TierOnMap` | The boss on the map and its tier. |
| `PlayToVictory()` | Places a tower that pops everything and plays until the game is won. |
| `SpawnTier(tier)` | Puts a tier on the map now, without playing to its round. Give the setup `SpawnRounds` far ahead, such as `[100]`. |
| `InHook(boss, context => ...)` | Runs something in the boss's next `OnTick`, with its context: an attack your boss has as a method, `InHook(boss, context => boss.Blizzard(context))`. The test fails with what it throws. |
| `HurtBoss(share)`, `GoToSkull(skull)`, `BeatBoss()`, `Hurt(bloon, damage)` | Hit the boss for a share of its most health, until it is at a skull, or until it is beaten and gone; hit any bloon. |
| `PlaceTower("DartMonkey-020", x, y)`, `TowersOnMap`, `SellTower(tower)`, `SelectTower(tower)` | A tower for nothing, and the towers there are; one sold, or selected, as the player does it. |
| `BloonsOnMap(id)`, `ClearBloons(id)` | The bloons of an id, or all but the boss; the same taken off the map. |
| `WaitFrames(frames)`, `MatchFrame`, `PlayRound()` | Wait in simulation frames, which a boss's own times are counted in; play the round to its end, when CBC saves it. |
| `PanelOnScreen(boss)`, `ShieldBarOnScreen`, `ShieldOnScreen`, `TowerTextOnScreen`, `RingsOnMap(boss)`, `MarksOnMap(boss)`, `MusicPlaying`, `ScreenGlowNow`, `DrawFrames()` | What the boss shows, after the game has drawn some frames. |
| `RetryLastRound()`, `ContinueSavedGame()`, `SavedBossState(boss)`, `HasSavedGame` | Lose and retry the round, or continue the saved game from the main menu, so `SaveState` and `ResumedState` can be tested; what the last saved round holds. `SavedBossState` fails the test while no round is saved: wait for `HasSavedGame` first. |
| `HookCalls(boss, nameof(boss.OnSpawn))`, `HookErrors(boss, nameof(boss.OnSpawn))` | How many times a hook was called in the test, and how many of those calls threw. A call that threw is counted in `HookCalls` too, so `HookCalls(...) > 0` alone is no proof that the hook works. **A test fails by itself when a hook of any boss threw** (CBC catches it and logs it); a test that makes hooks throw on purpose sets `protected override bool ExpectsHookFailures => true;`. |
| `ToMainMenu()`, `WaitFor(...)`, `WaitForPopup(...)`, `CancelPopups()`, `LoseAndOpenDefeatScreen(...)`, `Screenshot(name)`, `Skip(reason)` | The rest. `Screenshot` only takes pictures in a windowed run with `CBC_SCREENSHOTS` set. A skipped test isn't counted as passed. |

`BossTestSetup` says what is played: `Tiers`, `Elite`, `SpawnRounds`, `BossEventRounds` (your `RoundSetJson`), `Chimps`,
`TierBosses` for a different boss per tier, `FirstRound` and `Lives`, and `Map`, `Cash`,
`BossHealth` and `BossSpeed` (CBC 2.19.0). A test that waits for a tier starts next to it
with lives to spare, as the game has no towers: `new BossTestSetup(boss.Boss) {SpawnRounds = [40], FirstRound = 39,
Lives = 5000}`.

Mod Helper's extensions on `InGame.instance` (`using BTD_Mod_Helper.Extensions;`) do the rest of what a test needs:
`GetBloons()`, `SpawnBloons(id, count, spacing)`, `GetCash()`, `AddCash(amount)`, `GetHealth()` and `SetHealth(lives)`.

`CBC_LANGUAGE=Norwegian` (any of the game's languages, by its English name) runs every test in that language and back:
set it in the same PowerShell before `Run-Tests.ps1`. Your `Localization/<Language>.json` texts are then the ones shown. The template's
[`MyBossModSetupTest`](../templates/MyBossMod/Tests/MyBossModSetupTest.cs) uses many of these. All from `SpawnTier` to
`DrawFrames` in the table are new in CBC 2.19.0. Tests aren't in what you release, so they may use a newer CBC than
`MinCbcVersion` names.

Close the game and run the template's [`Run-Tests.ps1`](../templates/MyBossMod/Run-Tests.ps1) in your mod's folder:

```powershell
powershell -ExecutionPolicy Bypass -File Run-Tests.ps1
```

It builds the mod (Debug, which has the tests), starts the game without a window, and says which tests passed, were
skipped and failed. The exit code is 0 only when tests ran and none failed or was skipped. `-Tests <class names>` runs only those, and `-Game <folder>` says
where the game is when the `btd6.targets` above the mod's folder doesn't. The script reads the mod's name and
`<Dependencies>` from the `.csproj`, so there is nothing to change in it, and only those mods are loaded. The `.csproj`'s
`AssemblyName` and `ModHelperData.Name` must be the same: the script stops when they aren't.

A run of all the tests also writes `TestResults/ingame.json`, the receipt a [release](#building-and-releasing-on-github)
needs. That takes a clone of this repository next to your mod's folder, or where `CbcRepo` in the `.csproj` says; the
script says at the end whether a receipt was written.

A Debug build copies your DLL, tests and all, to the game's `Mods` folder, and it stays there: the game you play next has
it. Build Release (`dotnet build -c Release`) before playing, or remove the DLL. The build may warn about
`Il2CppFacepunch.Steamworks.Win64.dll` (MSB3106): that comes from Mod Helper's `btd6.targets` and does no harm.

## What you can rely on

- **`CustomBossChallenge.Api` and `CustomBossChallenge.Api.Testing` are the API.** Everything else in CBC, public or not,
  can change in any release. Use only these two in what you release.
- Don't use CBC's `const`s from outside them: they are copied into your DLL when you build.
- `Api.Testing` is for your tests. Leave the tests out of Release builds, as the template does.

## Versions

- `ApiVersion => CbcApi.Version` records the API you built against. CBC refuses a boss built for a newer API than it has,
  or for one so old that it no longer runs it. The version only goes up for changes that can break a built mod.
- `MinCbcVersion` is the oldest CBC your boss runs on, 2.18.0 in the template. If you override or use something added
  after that, set it to the release that added it (its documentation says "since CBC x.y.z"). The
  [build on GitHub](#building-and-releasing-on-github) is made against that release. CBC 2.19.0 checks it for you: when a Debug
  build of your mod uses something newer than its `MinCbcVersion`, the log says what as the boss is added, and
  `BossContractTest` fails.
- `CbcApi.CbcVersion` is the version of the running CBC.

## Building and releasing on GitHub

A mod made from the template has a workflow, `.github/workflows/build.yml`. Push the mod's folder to a GitHub repository
of its own, and every push and pull request is built there, with nothing to set up. It builds against:

| What | Which version |
|---|---|
| `CustomBossChallenge.dll` | CBC's GitHub release that `MinCbcVersion` in your boss names (the highest, if you have several bosses) |
| MelonLoader and Mod Helper | The minimums in your `thunderstore.toml`. Mod Helper must be at least the one that CBC needs: 3.6.9 for 2.18.0 |
| The game's assemblies | `CI_DEPENDENCIES_REF` in the workflow, a commit of `doombubbles/btd6-ci-dependencies`. Raise it after a game update |

To build against another CBC DLL than the one in `Mods` yourself: `dotnet build -c Release -p:CbcDll=<path to the DLL>`.

A tag like `1.0.0` makes a GitHub release with your DLL and the notes from `CHANGELOG.md`. GitHub can't run the in-game
tests, so a release needs the receipt of a run on your machine:

1. Raise `Version` in `ModHelperData.cs`, and write what is new under **Unreleased** in `CHANGELOG.md`.
2. Have a clone of this repository next to your mod's folder, on the tag your `MinCbcVersion` names
   (`git checkout 2.18.0`): the receipt has a fingerprint of your code, and the release makes it again with that version's
   script.
3. Close the game and run `Run-Tests.ps1` without `-Tests`.
4. Commit everything, `TestResults/ingame.json` too, and check it as the release will:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .github/scripts/Check-Release.ps1 -Tag 1.0.0
   ```
5. Push the commit to the default branch, then the tag: `git tag 1.0.0`, `git push origin 1.0.0`.

Nothing is released when the tag isn't `Version`, the changelog has no notes, a test failed or was skipped, or the code
(also `thunderstore.toml`, a `README.md` and the pictures) changed after the tests ran. Then fix it, delete the tag and
push it again. After the release the workflow moves the **Unreleased** notes to a section for the version, in a commit on
the default branch: pull it. If that branch is protected against pushes, name the version's section `## [1.0.0]` yourself
before you tag.

## Publishing

Custom Boss Challenge is released [on GitHub](https://github.com/pedersebastian/CustomBossChallenge/releases), not on
Thunderstore, so the template's workflow makes no Thunderstore package. A player who downloads your mod in Mod Helper's mod
browser is asked whether to download CBC too, because of `Dependencies` in `ModHelperData.cs`. Anyone who installs your mod
by hand has to get CBC as well: the template's `README.md` says how to install both. Before the first release:

- Write what the boss does in `README.md`, and in one line as `Description` in `ModHelperData.cs`, which Mod Helper shows.
  `README.md` counts as the mod's code for the release check, so write it before you run the tests.
- Keep `Dependencies` in `ModHelperData.cs`. A mod made from an older template doesn't have the line: add
  `public const string Dependencies = "pedersebastian/CustomBossChallenge";`. Write it exactly like that, on a line without a
  comment. If your mod needs more mods, put a comma between them and no space: `"owner/Repository,owner/Other"`. It can't say
  which version you need, and a player who has an older CBC isn't offered the new one, so `MinCbcVersion` still counts.
  When CBC is missing as the game starts, the line also gives your mod the load error "Missing dependency
  pedersebastian/CustomBossChallenge" in Mod Helper.
- Give the repository the topic `btd6-mod` on GitHub (**About**, the cog): Mod Helper's mod browser, in the game and on the
  web, finds mods by it. It reads `ModHelperData.cs`, so `RepoOwner` and `RepoName` must be the repository's.
  Until Mod Helper has verified you as a mod maker, only players who turned on its setting for unverified mods see it.
- Give it the topic `cbc-mod` too: the website's [list of boss mods](https://pedersebastian.github.io/CustomBossChallenge/boss-mods.html)
  finds mods by that one, verified or not. The card shows the name, description, version and icon (`Icon.png`, or `Icon` in
  `ModHelperData.cs`). A fork is only listed when its `RepoOwner` and `RepoName` are the fork's own, and a mod that Mod Helper
  or CBC has banned isn't. A new mod can take a few minutes to show up.
- Choose a license and add it as `LICENSE`, if others may use your code: the template has none.
- After a game update, set `WorksOnVersion` in `ModHelperData.cs` to the version you tested.

A setup or share code with your boss says that it needs your boss when a player doesn't have your mod. The website shows
the boss by name; for it to show numbers and pictures, see
[the website](boss-api.md#the-website-and-the-share-code-package-374).
