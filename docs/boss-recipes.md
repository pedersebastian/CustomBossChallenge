# Boss mod recipes

Short pieces to copy, named by what you want your boss to do. [boss-mods.md](boss-mods.md) is the reference for each of
them: it says what every member does and what to look out for. These assume a boss class like the template's
([`MyBoss`](../templates/MyBossMod/MyBoss.cs)) and `using` lines as in [the reference](boss-mods.md#the-using-lines).

- [Send minions when the boss goes past a skull](#send-minions-when-the-boss-goes-past-a-skull)
- [Give the boss a portrait of its own](#give-the-boss-a-portrait-of-its-own)
- [Play the boss on rounds of its own](#play-the-boss-on-rounds-of-its-own)
- [Remember something over a retry](#remember-something-over-a-retry)
- [Freeze the towers near the boss](#freeze-the-towers-near-the-boss)
- [Warn of an attack before it hits](#warn-of-an-attack-before-it-hits)
- [Dash ahead without leaking](#dash-ahead-without-leaking)
- [Do something every few seconds](#do-something-every-few-seconds)
- [Get angry when it is low on health](#get-angry-when-it-is-low-on-health)
- [Put up a shield the towers have to break](#put-up-a-shield-the-towers-have-to-break)
- [Learn from the towers that hurt it](#learn-from-the-towers-that-hurt-it)
- [Call another boss](#call-another-boss)
- [Slow the towers near the boss](#slow-the-towers-near-the-boss)
- [Make the bloons near the boss faster](#make-the-bloons-near-the-boss-faster)
- [Eat a tower](#eat-a-tower)
- [Steal cash, and give it back](#steal-cash-and-give-it-back)
- [Get stronger with each minion on the map](#get-stronger-with-each-minion-on-the-map)
- [Show the player what the boss is up to](#show-the-player-what-the-boss-is-up-to)
- [Punish a sold tower](#punish-a-sold-tower)
- [Test that a skull is handled](#test-that-a-skull-is-handled)
- [Test an attack by itself](#test-an-attack-by-itself)
- [Change or remove what the host does](#change-or-remove-what-the-host-does)

Hooks that are new in CBC 2.18.0 (`OnSkull`, `BossTimer`, `TowersNear`, `Freeze`, `LockSelling`, `RandomAt` and the hit
helpers) need `MinCbcVersion => "2.18.0"` in your boss, so that an older CBC says it is too old instead of failing. The recipes
that say they are for CBC 2.19.0 need `"2.19.0"`, and those for 2.20.0 `"2.20.0"`.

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

Write them in code (CBC 2.19.0). A round you don't mention stays the game's:

```csharp
private static readonly string Rounds = new BossRoundSet()
    .Round(39).Bloons("White", 40, lasts: 12)
    .Round(40).Bloons("ZebraCamo", 10).Bloons("LeadRegrowFortified", 6, start: 5, lasts: 6)
    .AddTo(45).Bloons("Purple", 15)
    .ToJson();

public override string? RoundSetJson => Rounds;
```

`Round` replaces what the game has on that round, and `AddTo` adds to it. The ready-made
[`BossContractTest`](boss-mods.md#testing-in-the-game) finds a bloon the game doesn't have.

Or make `rounds.json` in the game's round set format (CBC's `Config/RoundSets/*.json` show it), build it into the DLL, and
return its text:

```xml
<ItemGroup>
    <EmbeddedResource Include="rounds.json" />
</ItemGroup>
```

```csharp
public override string? RoundSetJson => EmbeddedText("rounds.json");
```

A set that can't be read refuses the boss, and the log says why.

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
`System.Random`; see [Random that survives a retry](boss-mods.md#hooks). With more than one thing to remember, or a timer, use
[`BossState`](boss-mods.md#what-a-boss-remembers-by-name) (CBC 2.19.0).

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

A frozen tower looks like any other. With CBC 2.19.0 the player can see which ones it is and when they are back, if you put a mark on
each that was frozen:

```csharp
private static readonly Color Ice = new(0.35f, 0.8f, 1);

private static void Chill(BossContext boss)
{
    if (boss.OwnBoss is not { } body) return;
    foreach (var tower in boss.TowersNear(body, 60))
    {
        if (boss.Freeze(tower, 5)) boss.MarkTower(tower, VanillaSprites.IceMonkeyIcon, 5, Ice);
    }
}
```

## Warn of an attack before it hits

For CBC 2.19.0. An attack the player can see coming is one they can do something about, such as selling a tower or using an
ability. The ring fills up as the attack gets closer. If the boss is beaten first, neither the ring nor the attack is left:

```csharp
private const float Reach = 45, Warning = 2;

public override void OnMatchStart(BossMatchContext context) => context.Abilities.Every(12, Strike);

private static void Strike(BossContext boss)
{
    // The tower that costs the most, wherever it is
    if (boss.AllTowers(false).MaxBy(tower => tower.worth) is not { } target) return;
    var (x, y) = (target.Position.X, target.Position.Y);
    boss.ShowRing(x, y, Reach, Warning, new Color(1, 0.3f, 0.2f));
    boss.After(Warning, now =>
    {
        foreach (var tower in now.TowersNear(x, y, Reach)) now.Freeze(tower, 4);
    });
}
```

## Dash ahead without leaking

`Dash` (CBC 2.19.0) moves the boss along its path and stops before the exit, which on most maps is before the path's end:

```csharp
// 60 ahead, but never closer than 30 to the exit: the boss walks on by itself
public override void OnSkull(BossSkullContext context) => context.Dash(60, stopBefore: 30);
```

It returns how far it moved. A negative distance moves the boss back.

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

Since CBC 2.19.0 the same is one line, without a timer of your own:

```csharp
public override void OnMatchStart(BossMatchContext context) =>
    context.Abilities.Every(8, boss => boss.SpawnOwned("MyBossMinion", 3, 10));
```

It starts over with each tier, and stops while the boss lies dying.

## Get angry when it is low on health

For CBC 2.19.0. What the boss does and when is said once, at the start of the match; more in
[Abilities, said once](boss-mods.md#abilities-said-once):

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .BelowHealth(0.25f, Rage)
    .WhenHurt(share: 0.05f, withinSeconds: 1, cooldownSeconds: 5, boss => boss.Dash(40));

private static void Rage(BossContext boss)
{
    boss.SetSpeed(1.5f, float.PositiveInfinity);
    boss.ShowText("Rage!", boss.OwnBoss!);
}
```

A boss that is below a quarter when a game is continued doesn't get angry again, and `SetSpeed` isn't saved: if it should
still be fast, call `SetSpeed` again from `OnTick` when it isn't (`context.SpeedMultiplier`).

## Put up a shield the towers have to break

For CBC 2.19.0. The shield is a share of the boss's health, so it is as hard to break in every setup. CBC shows its bar:

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .AtEachSkull(boss => boss.AddShield(boss.MaxHealth * 0.1f, 15))
    // Towers that break it within its 15 seconds are paid for it: the boss is slow for a while
    .WhenShieldBroken(boss => boss.SetSpeed(0.5f, 5));
```

For a shield that melts by itself, or faster near some towers, give it no time and take from it in `OnTick`:

```csharp
// All of it in 20 seconds, and three times as fast near a Mortar Monkey
public override void OnTick(BossTickContext context)
{
    if (context.Shield <= 0) return;
    var hot = context.TowersNear(context.OwnBoss!, 60).Any(tower => tower.towerModel.baseId == "MortarMonkey");
    context.DrainShield(context.MaxShield / 20 / BossTimer.FramesPerSecond * (hot ? 3 : 1));
}
```

## Learn from the towers that hurt it

For CBC 2.20.0. At each skull the boss gets immune to the class of towers that hurt it most since the last one:

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities.AtEachSkull(Learn);

private static void Learn(BossContext boss)
{
    var hardest = boss.HardestHittingClass;
    if (hardest == TowerSet.None) return;
    boss.MakeImmune(hardest, boss.SecondsSinceSkull * 0.75f);
}
```

The time matters more than anything else. Three quarters of the time since the last skull follows how long the fight is, and it pays to
have two classes: against a Bloonarius of tier 3 with this rule, one class of towers needed 2.3 times as long as without it, and two
classes that did about the same damage 1.5 times. With an immunity until the next skull, one class never beat it, and with 15 seconds it was
hardly felt in a long fight. Try your own boss with towers of one class only.

## Call another boss

For CBC 2.20.0. A small Vortex comes in behind the boss at its second skull, and stuns towers as Vortex does. The id starts with your
boss's name and doesn't end with a digit, as a tier's does:

```csharp
private const string Helper = "MyBossVortex";

public override int AddToGameModel(GameModel gameModel) =>
    base.AddToGameModel(gameModel) + AddModel(gameModel, BossModels.CopyBoss(gameModel, "Vortex1", Helper, health: 2000, size: 0.5f));

public override IReadOnlyCollection<string> OwnedBloonIds => [Helper];

public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .AtSkull(2, boss => boss.SpawnOwned(Helper, 1, 0, -40));
```

`OnOwnedBloonPopped` tells when it is popped, and `OnOwnedBloonLeaked` when it leaks.

## Slow the towers near the boss

For CBC 2.19.0. Slow them for a moment again and again: a tower the boss has walked away from is then soon as fast as before,
and nothing has to be cleaned up.

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities.Every(0.5f, Chill);

private static void Chill(BossContext boss)
{
    foreach (var tower in boss.TowersNear(boss.OwnBoss!, 60)) boss.SlowTower(tower, 0.5f, 1);
}
```

`LockUpgrades`, `LockAbilities`, `LockSelling` and `Freeze` work the same way.

## Make the bloons near the boss faster

For CBC 2.19.0. Every bloon that is close to the boss runs at one and a half times its speed, and a second more after it has got
away. A new call starts the second over, so it is on for as long as they are near:

```csharp
private readonly BossTimer look = new();

public override void OnTick(BossTickContext context)
{
    // Four times a second is enough, and costs less than every frame
    if (context.OwnBoss is not { } boss || !look.Every(context.Frame, 0.25f)) return;
    foreach (var bloon in context.BloonsNear(boss, 80)) context.SetBloonSpeed(bloon, 1.5f, 1);
}
```

## Eat a tower

For CBC 2.19.0. This is the hardest thing a boss can do to a player, so it comes with a warning long enough to sell the tower
first, and pays back a part of it:

```csharp
public override void OnMatchStart(BossMatchContext context) => context.Abilities.AtLastSkull(Eat);

private static void Eat(BossContext boss)
{
    if (boss.TowersNear(boss.OwnBoss!, 150).MaxBy(tower => tower.worth) is not { } prey) return;
    boss.ShowRing(prey, 4, new Color(1, 0.2f, 0.1f));
    boss.GlowScreen(new Color(1, 0.2f, 0.1f, 0.5f), 4);
    var (x, y) = (prey.Position.X, prey.Position.Y);
    boss.After(4, now =>
    {
        // False when it was sold in time
        if (!now.DestroyTower(prey, payBack: 0.3f)) return;
        now.ShowEffect("BombShooter", "Contact", x, y, 2);
        now.PlaySound("BombShooter", "");
        now.Heal(now.MaxHealth * 0.05f);
    });
}
```

## Steal cash, and give it back

For CBC 2.19.0. `TakeCash` says how much it got, which is less than asked when the player has less:

```csharp
private double stolen;

public override string? SaveState(BossMatchContext context) => new BossState().Set("stolen", stolen).ToString();

public override void OnMatchStart(BossMatchContext context) => stolen = BossState.Read(context.ResumedState).Get("stolen", 0.0);

public override void OnSkull(BossSkullContext context)
{
    if (context.IsChimps) return;                          // no cash is made there: taking it isn't fair
    var taken = context.TakeCash(context.Cash * 0.1);
    stolen += taken;
    context.ShowText($"-${taken:N0}", context.Bloon, MapTextLook.Gold);
}

public override void OnTierDefeated(BossTierContext context)
{
    context.GiveCash(stolen);
    stolen = 0;
}
```

## Get stronger with each minion on the map

For CBC 2.19.0. `OwnedBloons` counts them, also the ones from before a retry, so there is no count of your own to keep right:

```csharp
private const string Minion = "MyBossMinion";

public override IReadOnlyCollection<string> OwnedBloonIds => [Minion];

public override void OnMatchStart(BossMatchContext context) => context.Abilities
    .Every(2, boss => boss.Heal(boss.MaxHealth * 0.002f * boss.OwnedBloons(Minion).Count));

// Each one popped costs it something
public override void OnOwnedBloonPopped(OwnedBloonContext context) => context.SetSpeed(0.7f, 1);
```

## Show the player what the boss is up to

For CBC 2.19.0. A panel under the health bar, drawn by CBC, and a line about the tower the player has selected:

```csharp
private readonly BossTimer blizzard = new();

public override void OnMatchStart(BossMatchContext context)
{
    blizzard.Stop();
    context.Panel.TowerText = (boss, tower) => boss.IsFrozen(tower) ? $"Frozen for {boss.FreezeSecondsLeft(tower):0} s" : null;
}

public override void OnTick(BossTickContext context)
{
    context.Panel.Visible = context.IsAlive;
    if (!context.IsAlive) return;

    if (blizzard.Every(context.Frame, 10))
    {
        foreach (var tower in context.TowersNear(context.OwnBoss!, 80)) context.Freeze(tower, 3);
    }

    context.Panel.Text = "Blizzard";
    context.Panel.Gauge = 1 - blizzard.SecondsLeft(context.Frame) / 10;
}
```

Give it texts in the player's language in a real boss: see [Pictures, assets and texts](boss-mods.md#pictures-assets-and-texts).

## Punish a sold tower

What the player does to towers, Mod Helper tells your mod's main class: override `OnTowerSold`, `OnTowerPlaced`,
`OnTowerUpgraded` or `OnAbilityCast` in it. They come in every game, also without your boss, and without a context. So leave a
note for the boss there, and let `OnTick` act on it:

```csharp
public class SellWatcher : BloonsTD6Mod
{
    public override void OnTowerSold(Il2CppAssets.Scripts.Simulation.Towers.Tower tower, float amount) => GreedyBoss.Sold++;
}

public abstract class GreedyBoss : ModCustomBoss
{
    internal static int Sold;

    public override void OnMatchStart(BossMatchContext context) => Sold = 0;

    public override void OnTick(BossTickContext context)
    {
        var sold = Sold;
        Sold = 0;
        if (context.IsAlive && sold > 0) context.AddShield(context.MaxHealth * 0.02f * sold, 20);
    }
}
```

In your mod, put `OnTowerSold` in the `ModMain` you have, and the rest in your boss.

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

`BossContractTest` (CBC 2.19.0) does this and more without a test of your own: see
[Testing in the game](boss-mods.md#testing-in-the-game).

## Test an attack by itself

For CBC 2.19.0. Put the tier on the map at once, with a tower near it, and run the attack in the boss's next `OnTick`:

```csharp
public class MyBossModFreezeTest : BossModTest
{
    protected override IEnumerator Run()
    {
        var boss = ModContent.GetInstance<MyBoss>();
        // The rounds of the tiers are far away: the test brings the boss itself. It stands still, to have it where the tower is
        yield return StartBossGame(new BossTestSetup(boss.Boss) {Tiers = 1, SpawnRounds = [100], FirstRound = 39, Lives = 5000, BossSpeed = 0.1f});
        yield return SpawnTier(1);
        var tower = PlaceTower("DartMonkey-020", 0, 0);

        var frozen = false;
        yield return InHook(boss, context =>
        {
            foreach (var near in context.TowersNear(tower.Position.X, tower.Position.Y, 50)) context.Freeze(near, 5);
            frozen = context.IsFrozen(tower);
        });
        Assert(frozen, "The tower is frozen");

        // And free again when the time is up
        yield return WaitFrames(6 * 60);
        yield return InHook(boss, context => frozen = context.IsFrozen(tower));
        Assert(!frozen, "The tower is free after 5 seconds");

        yield return BeatBoss();
        yield return ToMainMenu();
    }
}
```

In place of the loop, call the method your boss has for the attack: `InHook(boss, context => boss.Blizzard(context))`.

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

To have nothing of the host but its looks and sounds, take it all away and give the boss skulls again (CBC 2.19.0):

```csharp
protected override IEnumerable<BloonModel> CreateModels(GameModel gameModel)
{
    foreach (var model in base.CreateModels(gameModel))
    {
        BossModels.RemoveHostAbilities(model);
        BossModels.SetSkulls(model, gameModel, [0.75f, 0.5f, 0.25f], 2);
        yield return model;
    }
}
```

The numbers of the other hosts are changed as the Lych's are, such as `StunTowersInRadiusActionModel.stunDuration` for Vortex. To check
it, read the models back in a test, as Frostbite's does: its models heal nothing and `Lych1` still heals. A host's
timers and animations still run, only without the effect; whether a model you change is the one you want is for a test
to say, so play a tier with it.
