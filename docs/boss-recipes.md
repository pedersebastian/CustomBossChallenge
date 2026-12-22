# Boss mod recipes

Short pieces to copy, named by what you want your boss to do. [boss-mods.md](boss-mods.md) is the reference for each of
them: it says what every member does and what to look out for. These assume a boss class like the template's
([`MyBoss`](../templates/MyBossMod/MyBoss.cs)) and `using` lines as in [the reference](boss-mods.md#the-using-lines).

- [Send minions when the boss goes past a skull](#send-minions-when-the-boss-goes-past-a-skull)
- [Give the boss a portrait of its own](#give-the-boss-a-portrait-of-its-own)
- [Play the boss on rounds of its own](#play-the-boss-on-rounds-of-its-own)
- [Remember something over a retry](#remember-something-over-a-retry)
- [Freeze the towers near the boss](#freeze-the-towers-near-the-boss)
- [Dash ahead without leaking](#dash-ahead-without-leaking)
- [Do something every few seconds](#do-something-every-few-seconds)
- [Test that a skull is handled](#test-that-a-skull-is-handled)
- [Change or remove what the host does](#change-or-remove-what-the-host-does)

Hooks that are new in CBC 2.18.0 (`OnSkull`, `BossTimer`, `TowersNear`, `Freeze`, `LockSelling`, `RandomAt` and the hit
helpers) need `MinCbcVersion => "2.18.0"` in your boss, so that an older CBC says it is too old instead of failing.

## Send minions when the boss goes past a skull

The minion is a bloon of your own: add its model in `AddToGameModel` and list its id in `OwnedBloonIds`, as in
[Minions](boss-mods.md#minions). Then send it from `OnSkull`:

```csharp
private const string Minion = "MyBossMinion";

public override IReadOnlyCollection<string> OwnedBloonIds => [Minion];

public override void OnSkull(BossSkullContext context)
{
    // More of them at each skull: 5, 10, 15 ...
    InGame.instance.SpawnBloons(Minion, 5 * context.Skull, 20);
}
```

`context.Skull` counts from 1 and `context.IsLast` is true for the last one. CBC finds a skull from the boss's health each
frame, so there is nothing to patch.

## Give the boss a portrait of its own

Put `Portrait.png` in your project (`btd6.targets` embeds a `.png`) and return its texture GUID. The
small icon on the boss panel is `HudIconSprite`:

```csharp
public override string? PortraitSprite(bool elite) => ModContent.GetTextureGUID<ModMain>("Portrait");

public override string? HudIconSprite(bool elite) => ModContent.GetTextureGUID<ModMain>("Portrait");
```

Without one the boss has its host's picture. More in [Pictures, assets and texts](boss-mods.md#pictures-assets-and-texts).

## Play the boss on rounds of its own

Make `rounds.json` in the game's round set format (CBC's `Config/RoundSets/*.json` show it), build it into the DLL, and
return its text:

```xml
<ItemGroup>
    <EmbeddedResource Include="rounds.json" />
</ItemGroup>
```

```csharp
public override string? RoundSetJson => ReadFile("MyBossMod.rounds.json");

private static string? ReadFile(string name)
{
    using var stream = typeof(MyBoss).Assembly.GetManifestResourceStream(name);
    if (stream == null) return null;
    using var reader = new System.IO.StreamReader(stream);
    return reader.ReadToEnd();
}
```

The name is your `RootNamespace`, a dot and the file's name. `RoundSetJson` is read before the main menu, so it reads the
file itself. A set that can't be read refuses the boss, and the log says why.

## Remember something over a retry

CBC calls `SaveState` at the end of each round and gives the text back as `ResumedState` after Retry Last Round or in a
continued game. Return only what you need, and read it in `OnMatchStart`:

```csharp
private int attacks;

public override string? SaveState(BossMatchContext context) => attacks.ToString();

public override void OnMatchStart(BossMatchContext context)
{
    // Forget what the last match left, then take back what was saved
    attacks = int.TryParse(context.ResumedState, out var saved) ? saved : 0;
}
```

For random numbers that come out the same the second time, use `context.RandomAt(position, stream)` instead of your own
`System.Random`; see [Random that survives a retry](boss-mods.md#hooks). A timer carries over the same way: return its
`SecondsLeft(context.Frame)` from `SaveState`.

## Freeze the towers near the boss

`TowersNear` finds the towers, and `Freeze` stops their attacks for some seconds. CBC puts each one back when its time is
up, and all of them when the match ends:

```csharp
public override void OnSkull(BossSkullContext context)
{
    foreach (var tower in context.TowersNear(context.Bloon, 400)) context.Freeze(tower, 5);
}
```

`LockSelling(tower, seconds)` does the same for selling. Effects still on when a round ends are not carried into Retry Last
Round or Continue (the round is saved without them): the towers are free then, and a boss that wants them frozen again
applies the effect again from its hooks. To let them go before the time is up, for example when the boss is beaten, call
`context.ReleaseTowers()` (new in CBC 2.19.0).

## Dash ahead without leaking

`SetPath` with a new distance moves the boss along its path. `DistanceToExit` (new in CBC 2.19.0, so set `MinCbcVersion`
to it) is how far it can go before it leaks, which on most maps is before the path's `Length`:

```csharp
public override void OnSkull(BossSkullContext context)
{
    // 60 ahead, but never closer than 30 to the exit: the boss walks on by itself
    var ahead = System.Math.Min(60, context.DistanceToExit - 30);
    if (ahead <= 0) return;
    context.Bloon.SetPath(context.Bloon.path, context.Bloon.DistanceTraveled + ahead, true);
}
```

## Do something every few seconds

A `BossTimer` counts simulation frames, so it takes the same time at any speed. Give it `context.Frame` from `OnTick`:

```csharp
private readonly BossTimer attack = new();

public override void OnTick(BossTickContext context)
{
    if (context.OwnBoss == null) return;                    // another boss is on the map
    if (attack.Every(context.Frame, 8)) InGame.instance.SpawnBloons("MyBossMinion", 3, 30);
}
```

`Every` starts on the first call and goes off every 8 seconds from then. `Fire` is for something that happens once. A
timer you keep in a field starts over after a retry: see [Timing in seconds](boss-mods.md#hooks) for how to carry it over.

## Test that a skull is handled

A test plays the boss to its end with a tower that pops everything, and asks how many times CBC called your hook. It goes
in `Tests/` of your mod and runs with `Run-Tests.ps1`, as in [Testing in the game](boss-mods.md#testing-in-the-game):

```csharp
public class MyBossModSkullTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var boss = ModContent.GetInstance<MyBoss>();
        Assert(boss.IsRegistered, boss.RegistrationProblem ?? "Custom Boss Challenge added the boss");

        // Round 39, with the tier on round 40 and lives to spare: the game has no towers
        var setup = new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [40], FirstRound = 39, Lives = 5000};
        yield return StartBossGame(setup);
        yield return WaitForTier(1);

        yield return PlayToVictory();
        // CBC counts a call before it makes it, but the test fails by itself if the hook threw (HookErrors says how often)
        Assert(HookCalls(boss, nameof(boss.OnSkull)) > 0, "The boss went past a skull and CBC told it");

        yield return ToMainMenu();
    }
}
```

Give the test class a name that starts with your mod's, as tests are picked by class name. `OnSkull` is only called for
the skulls a tier has, and the Boss Creator's setup can change how many.


## Change or remove what the host does

A boss gets everything its host does: a boss made from the Lych heals itself every 9 seconds, makes tombstones and freezes
towers, whether you want it or not. [What the host brings](boss-mods.md#what-the-host-brings) lists what each host has.
Change its models in `CreateModels`, which gets copies, so the game's own Lych is left alone. Take the behaviour by its type
and change its numbers; keep the model itself, since the host's triggers name it:

```csharp
using Il2CppAssets.Scripts.Models.Bloons.Behaviors;

// A boss made from the Lych that doesn't heal itself
protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
{
    foreach (var model in base.CreateModels(gameModel))
    {
        foreach (var heal in model.GetBehaviors<HealSelfActionModel>())
        {
            heal.healAmount = 0;
            heal.healPercent = 0;
            heal.bossSkullIncreasePercent = 0;
        }
        yield return model;
    }
}
```

The same goes for the other hosts' numbers, such as `StunTowersInRadiusActionModel.stunDuration` for Vortex. To check
it, read the models back in a test, as Frostbite's does: its models heal nothing and `Lych1` still heals. A host's
timers and animations still run, only without the effect; whether a model you change is the one you want is for a test
to say, so play a tier with it.
