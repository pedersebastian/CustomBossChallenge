# Your first boss, step by step

From nothing to a boss with attacks, minions, a panel, a test and a release. The boss is the Magpie: it steals the player's cash,
and gives it back to those who beat it. It takes an evening, and there is something to see in the game after every step.

It needs CBC 2.19.0 or newer. What each member does in full is in [boss-mods.md](boss-mods.md), and more attacks to copy are in
[boss-recipes.md](boss-recipes.md).

## 1. A boss in the game

Set up what [boss-mods.md](boss-mods.md#what-you-need) lists, and make the mod from the template:

```powershell
powershell -ExecutionPolicy Bypass -File tools/New-BossMod.ps1 -Name Magpie -Host Dreadbloon -Owner your-github-name
```

In the new folder `MagpieMod`, start a game with the boss on the map:

```powershell
powershell -ExecutionPolicy Bypass -File Play.ps1
```

This is how you look at every change from now on: close the game, change the code, run `Play.ps1`. `-Tier 3 -Elite` starts with another
tier, and `-Health 0.1` with a boss that is beaten soon. For now the Magpie is a Dreadbloon with another name.

In `Magpie.cs`, set the version that this tutorial needs. A player with an older CBC is then told to update, instead of getting
errors in a match:

```csharp
public override string MinCbcVersion => "2.19.0";
```

## 2. How strong it is

`TierHealth`, `EliteTierHealth` and `TierSpeed` are its health and speed, a number for each tier. To see what they mean, press F8 in
the game and write `boss compare Magpie`: it shows them next to the game's own bosses. A good start is the health of a boss you find
about right, and to change it once the attacks are there. A boss that does a lot needs less health.

## 3. A clean slate

The host's attacks come along: a Dreadbloon has its armour and its rocks. The Magpie should do only what you write, so take
them away and give it skulls of its own. At each skull it can't be hurt for two seconds:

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

Play it, and write `boss skull` in the console: its health goes down to the next skull.

It still looks like a Dreadbloon. Give it the colours of a magpie, from the dark parts of the body to the light ones:

```csharp
public override IReadOnlyList<string>? BodyColours => ["#05070F", "#1B3A6B", "#F2F6FF"];
```

## 4. The first attack

An attack is a method that gets a `BossContext`: everything a boss can do to a match is a member of it. The Magpie takes a tenth
of the cash, says so on the map, and puts up a shield:

```csharp
private double stolen;

private void Steal(BossContext boss)
{
    var taken = boss.TakeCash(boss.Cash * 0.1);
    stolen += taken;
    boss.ShowText($"-${taken:N0}", boss.OwnBoss!, MapTextLook.Gold);
    boss.PlaySound("BananaFarm", "");
    // Gone after 12 seconds if the towers don't break it first
    boss.AddShield(boss.MaxHealth * 0.1f, 12);
}
```

It isn't called by anything yet. That comes in step 7, where all the attacks get their times.

## 5. An attack the player can see coming

It swoops down on the tower that is worth the most. A ring shows where for two seconds, and then every tower inside it stops for
three:

```csharp
private static void Swoop(BossContext boss)
{
    if (boss.AllTowers(false).MaxBy(tower => tower.worth) is not { } target) return;
    var (x, y) = (target.Position.X, target.Position.Y);
    boss.ShowRing(x, y, 45, 2, new Color(1, 0.3f, 0.2f));
    boss.After(2, now =>
    {
        foreach (var tower in now.TowersNear(x, y, 45)) now.Freeze(tower, 3);
    });
}
```

Warn before what hurts. A player who loses to something they saw coming tries again, and one who never knew what happened doesn't.

## 6. Minions

Chicks are Ceramic Bloons with another name, that belong to the boss. A bloon of the boss's own has to be in `OwnedBloonIds` and be
added to the game's model:

```csharp
private const string Chick = "MagpieChick";

public override IReadOnlyCollection<string> OwnedBloonIds => [Chick];

public override int AddToGameModel(GameModel gameModel)
{
    var added = base.AddToGameModel(gameModel);
    if (gameModel.DoesBloonExist(Chick)) return added;
    var chick = BossModels.Copy(gameModel, "Ceramic", Chick);
    chick.RemoveAllChildren();
    BossModels.SetSpeed(chick, 20);
    BossModels.Tint(chick, new Color(1, 0.8f, 0.2f));
    return added + AddModel(gameModel, chick);
}
```

## 7. When it does what

Say it once, when the match starts. CBC keeps the times and starts them over with each tier:

```csharp
public override void OnMatchStart(BossMatchContext context)
{
    stolen = BossState.Read(context.ResumedState).Get("stolen", 0.0);
    context.Abilities
        .OnArrival(boss => boss.Announce("Something shiny!"))
        .AtEachSkull(Steal)
        .Every(12, 6, Swoop)
        .Every(8, boss => boss.SpawnOwned(Chick, 3, 8, 10))
        // Angry when there is little left of it
        .BelowHealth(0.25f, boss => boss.SetSpeed(1.5f, float.PositiveInfinity));
}
```

The first line is for the player who retries a round or continues a saved game: the boss has to know what it stole before that. `SaveState`
is the other half of it, and the cash goes back when the tier is beaten:

```csharp
public override string? SaveState(BossMatchContext context) => new BossState().Set("stolen", stolen).ToString();

public override void OnTierDefeated(BossTierContext context)
{
    context.GiveCash(stolen);
    stolen = 0;
}
```

Fields of a boss live as long as the game runs. Set each of them in `OnMatchStart`, or the next match starts with what the last one
left.

## 8. Tell the player

A small panel under the health bar says how much is gone, with a pip for each chick on the map:

```csharp
public override void OnTick(BossTickContext context)
{
    context.Panel.Visible = context.IsAlive;
    context.Panel.Icon = VanillaSprites.CoinIcon;
    context.Panel.Text = $"Stolen: ${stolen:N0}";
    context.Panel.MostPips = 6;
    context.Panel.Pips = context.OwnedBloons(Chick).Count;
}
```

Texts can be translated: `SetupProblem` in the template shows how, and more is in [boss-mods.md](boss-mods.md#pictures-assets-and-texts).

## 9. Test it

A boss has more ways to go wrong than you want to play through by hand: every tier, Elite, a retry in the middle of a tier, a
saved game that is continued. This test does all that for a tier:

```csharp
public class MagpieContractTest : BossContractTest
{
    protected override ModCustomBoss Boss => ModContent.GetInstance<MyBoss>();
}
```

(In your mod it is `GetInstance<Magpie>()`.) `Run-Tests.ps1` starts the game, runs the tests of the mod and says how it went. A test of your
own for each attack is a few lines more: see [Test an attack by itself](boss-recipes.md#test-an-attack-by-itself).

## 10. Give it to others

- Write what the boss does in `README.md` and in `Description` in `ModHelperData.cs`.
- Give it [a portrait of its own](boss-recipes.md#give-the-boss-a-portrait-of-its-own).
- Set `DifficultyWeight` when it is much easier or harder than the game's bosses.
- Put the mod on GitHub. Its workflow builds it, and a tag makes a release: see
  [Building and releasing on GitHub](boss-mods.md#building-and-releasing-on-github).

Never change `BossName` after that: it is in every setup and code that players have saved.
