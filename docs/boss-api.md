# Boss API (#363): design notes and findings

**To make a boss mod, read [boss-mods.md](boss-mods.md).** This page is about why the API is the way it is.

How other mods add bosses to Custom Boss Challenge (CBC). The work is split into the sub-issues of #363 and goes into the
branch `boss-api` (CONTRIBUTING.md, "The boss API branch"). This file is for boss mod authors, with the notes of how the
API came to be: first what the spike (#367) found and decided, then one section per part of the API. To start a boss mod,
copy `TestBoss/`, the smallest one there is.

## Findings (spike #367)

Tested 2026-12-06 on the **Epic install** (BTD6 58.0, MelonLoader 0.7.2, Mod Helper 3.6.14 with the
`BTD6EpicGamesModCompat` plugin). Not tested: Steam (no Steam install on the machine used).

Two throwaway mods, not kept: `ZzSpikeCore.dll`, which stands in for CBC's base class
(`abstract class SpikeBoss : NamedModContent`) and logs `ModContent.GetContent<SpikeBoss>()`, and `AaSpikeBoss.dll`,
which references `ZzSpikeCore.dll` **and the real `CustomBossChallenge.dll`**, has a subclass of `SpikeBoss`, and calls
a CBC type (`BossList.Vanilla`). The names were chosen so the boss mod sorts before the mod it needs. The game was
started with `moddingDev -batchmode --modhelper.only=AaSpikeBoss;ZzSpikeCore;CustomBossChallenge;` and quit from the
title screen.

### 1. Loading

- **A mod that references another mod's DLL loads and runs on the Epic install.** The compat plugin retargets both
  (`Retargeted [AaSpikeBoss ...] to BloonsTD6-Epic`), and calls into `CustomBossChallenge.dll` worked.
- **Load order was right with and without `[assembly: MelonAdditionalDependencies(...)]`**: the mod it needs was listed
  and initialised first in both runs, although it sorts after it by name. MelonLoader resolves the reference itself.
  Use the attribute anyway: it is what makes the next point readable.
- **When the needed mod is missing, MelonLoader says so, and the boss mod fails to load its types.** The log has
  "'AaSpikeBoss' is missing the following dependencies: 'ZzSpikeCore'", with the note that this warning will become an
  error in a future MelonLoader. The mod still starts, but Harmony's `AccessTools` logs
  `ReflectionTypeLoadException: Could not load file or assembly 'ZzSpikeCore'` and none of its code runs. The game
  itself keeps working. So a boss mod without CBC is harmless to the game, and the player's hint is MelonLoader's
  missing-dependency warning; a boss mod must not rely on its own code to explain it. Put CBC in the Thunderstore
  dependencies, so a mod manager installs it. Since #559 the template also sets `Dependencies` in `ModHelperData.cs`:
  Mod Helper 3.6.15 can still read it when the mod's other types don't load, and gives the mod the load error
  "Missing dependency pedersebastian/CustomBossChallenge".
- **Not tested:** a boss mod built against another CBC version than the installed one. The assembly version of the mod is
  `1.0.0.0` (no `AssemblyVersion` is set), so the API's own version number is what to check, not the assembly's.

### 2. Discovery

- **A subclass in one mod of a `ModContent` base class in another mod is found.** `ModContent.GetContent<T>()` returned
  the boss mod's instance from the other mod, with `Id` `AaSpikeBoss-SpikeOne` and `Name` `SpikeOne`.
- **When:** the instance exists already in `OnApplicationStart`, so a registry reading `GetContent<ModCustomBoss>()`
  there or later is complete. Mod Helper calls `Register()` on it later, at the title screen (about 10 s after start,
  "Registering ModContent for ..."), still before the main menu where CBC adds its models.
- **`ModContent.Register()` is abstract**: the base class has to implement it (it can do nothing, or validate and
  register with the registry).
- **A base class defined in CBC itself is not tested yet.** The spike used a third DLL for the base, which is the same
  mechanism. The test boss (#369) is the first run of the real thing; if it fails, the fallback is a plain
  `CbcApi.Register(definition)` call from the boss mod's `OnApplicationStart`.

### 3. Tests

- CBC's in-game tests are Mod Helper `ModTest`s: `CustomBossTest : ModTest` (Tests/CustomBossTest.cs), found through the
  same `ModContent` reflection, and run per mod with `-q test mod <ModName>`. `CBC_TESTS` and `CBC_SUITE` are CBC's own
  filter (`Tests/TestSuite.cs`) on top.
- So a boss mod's tests can already be Mod Helper `ModTest`s in its own DLL, and run with
  `--modhelper.only=<BossMod>;CustomBossChallenge;` `-q test mod <BossMod>`. What is missing is CBC's helpers
  (start a custom game, 10x fast forward, screenshots, the quick/full selection, the receipt and source hash): they have to
  become public (#375).

### 4. Localization

- Texts go through Mod Helper: `ModContent.Localize<TheMod>(key, english)`, with the mod's `Localization/<Language>.json`
  files embedded (`btd6.targets` embeds `Localization/**/*.json` by itself). A boss mod uses the same with its own mod
  type, and `NamedModContent` registers a definition's display name and description.
- CBC's `Menus/Texts.Key`, `LanguageText` (Arabic shaping) and `.T()` are CBC's own layer on top; a boss mod that wants
  Arabic shaped text needs them public, or can ask CBC to shape a string (#372).
- `.github/scripts/Check-Localization.ps1` takes `-Root`, so the same checks can run in a boss mod's repository, but its
  "every text in `Menus/Texts.cs`" check is specific to CBC and has to be made optional (#376).

### 5. Building against CBC

- **`btd6.targets` already has the way:** `<Dependencies>CustomBossChallenge</Dependencies>` in the boss mod's `.csproj`
  references `Mods\**\CustomBossChallenge.dll` (and `Disabled Mods`), and the `--modhelper.only` launch profile includes it.
  The spike built exactly that way.
- **CI** (a boss mod's GitHub Actions) has no game folder. CBC's own `build.yml` shows the pattern for Mod Helper: download
  the DLL into `BloonsTD6/Mods/` before building. A boss mod does the same with a CBC release's DLL. To confirm in #368: that
  every CBC release has `CustomBossChallenge.dll` as an asset.
- **The API version is a `const` on purpose** (`CbcApi.Version`). A `const` is copied into the boss mod when it is built,
  so a boss that returns it as its `ApiVersion` carries the version it was *built against*, which is what CBC wants to
  check. What a boss mod reads about CBC *while it runs* must not be a `const`, or it would be frozen at build time too:
  CBC's own version is `CbcApi.CbcVersion` (not `ModHelperData.Version`, which is a `const`). See [Versions](#versions).

### 6. Ids

- A mod boss is a `BossType` value the game doesn't use (the branch's Gildebloon is 100, and works: "Own boss type works",
  docs/gildebloon.md). The game only gets the host's boss data and the model ids, never the number.
- Everything stored uses names (`BossNameConverter`, tier tokens, share codes, `BossOptions.BossIdOf`, the game's
  `bossBloonType`), so numbers can be handed out at load, in registration order, and never saved. Start well above the
  game's seven (0-6), for example at 1000, and test that no file or code holds a number (#368).
- Where the game or CBC meets a number it doesn't know, `BossHud.HudIcon` falls back to `MissingSprite`: every `switch` on
  `BossType` in CBC needs a look when the registry is introduced (`DifficultyRating`, `BossHud`, `BossEditorSection`).

## Versions

What CBC refuses, and what a boss mod has to say about itself (#399):

- **`ApiVersion`**: a boss writes `=> CbcApi.Version` in its own code. CBC runs the versions from `CbcApi.OldestVersion`
  to `CbcApi.Version`, and refuses a boss outside them with a message in the log.
- **`Version` goes up** only for a change that can break a boss built against the version before: something public removed
  or its signature changed, or a hook that means something else. `OldestVersion` goes up with it, unless CBC keeps what
  the older bosses use working. Adding to the API changes neither.
- **`MinCbcVersion`**: a boss that overrides or uses anything added after 2.18.0 sets it to the release that added it. An
  older CBC would otherwise load the boss and never call the new hook, or fail where the boss uses what is not there.
- **A boss for the next release, run on the branch.** A Debug build of CBC (not a release) reads the environment variable
  `CBC_PRETEND_VERSION`, like `2.18.0`, as its own version for this check, so a boss that sets `MinCbcVersion` to a release not
  out yet can be run and tested on a build of the branch, whose version is the last release's until the release is made.
  A Release build ignores it.
- **For CBC**: a member added after 2.18.0 says "since CBC x.y.z" in its XML doc. `ApiVersion` stays abstract (a default
  in CBC would report CBC's version for every boss). Add to the context objects rather than put new types in the signature
  of a virtual member: both checks are read from the boss itself, so they only work while an older CBC can still create it.
- **CBC's running version** is `CbcApi.CbcVersion`.

## Decisions

CBC is not published on Thunderstore (#400), so what is said below about a Thunderstore dependency does not apply to it.

1. **The API types live in `CustomBossChallenge.dll`**, in the namespace `CustomBossChallenge.Api`. The spike shows no need
   for a separate DLL, and a boss mod can't run without CBC anyway. The pure parts (registry, names, ids) stay in the files
   `Shared/` builds, free of the game's types, for the unit tests.
2. **Discovery by `ModContent`** (`ModCustomBoss : NamedModContent`), not an explicit `Register` call. The registry reads
   `ModContent.GetContent<ModCustomBoss>()` at the main menu, and again whenever a boss shows up late. Fallback in 2 above.
3. **The stored name is the plain name** (`Gildebloon`), as in the `CBC8:` codes the branch writes. Two bosses with the same
   name: the second is refused and logged with its mod's name. Names compare without case but are kept as written.
4. **A boss mod references CBC with `<Dependencies>CustomBossChallenge</Dependencies>`**, and declares
   `[assembly: MelonAdditionalDependencies("CustomBossChallenge")]` and the Thunderstore dependency
   `pedersebastian-CustomBossChallenge`. The API version is a `const` (a boss carries the version it was built against), and a boss states the lowest CBC it needs.

Left open on purpose, for the owner: what happens to a setup whose boss mod is missing (#373), and where Gildebloon's mod
lives (#376).

## The registry (#368)

What exists after the first slice (`Api/`, `Config/BossRegistry.cs`):

- **`BossRegistry`** (free of the game's types, so unit-tested) knows every boss: the game's seven and the mod bosses.
  `BossList` is a thin facade over `BossRegistry.Default`, so everything that listed or parsed bosses before still goes
  through it. A mod boss gets a `BossType` value from 1000 up when it registers, in registration order, which can differ
  between runs: nothing may store it, everything stored goes by name. Mod bosses are listed by name after the game's.
- **Names:** letters and digits, starting with a letter, at most 32 long, not ending with a digit (the tier goes there) or
  with `Elite`, and not `Random`, the name of a round set (`Default`, `ChimpsBoss`, `ChimpsBloonarius`) or of a bloon the
  game's bosses bring (`Tombstone`, `MiniLych`...: the boss's `Tombstone1` would be the game's). Taken names are refused,
  ignoring case: the first boss keeps it.
- **Hosts:** `BossRegistry.Hosts`, the game's bosses but Diamondback. Tried in the game (58.2), a boss made from Diamondback
  plays, but its body is the game's own `DiamondbackHead1`, `DiamondbackMiddle1` and `DiamondbackTail1`, so a boss that changed
  its body would change the game's too. Refused from the start: letting it in later breaks nobody, the other way would.
  A boss the game gets later is refused until it is on the list.
- **`ModCustomBoss : NamedModContent`** is what a boss mod extends. Abstract: `BossName`, `Host`, `ApiVersion`,
  `TierHealth`, `EliteTierHealth`, `TierSpeed`. Optional: `EliteTierSpeed`, `MinCbcVersion`, `IsAvailable`, and the rating
  numbers (`DifficultyWeight`, `SkullWeight`, `OwnSkulls`, `EliteOwnSkulls`). By default CBC makes the models of the five
  tiers and the five Elite tiers from the host's, with the tables' health and speed; a boss with models of its own
  overrides `AddToGameModel`.
- **Tiers 6 to 10 (#467).** A setup can have up to ten tiers; CBC makes tiers 6-10 from your tier 5 with 1.5 times the
  health for each tier and stronger abilities (spawn counts, stuns, armour and shields, found from the kinds of behaviour
  the model has). Two optional ways to shape them, both since CBC 2.18.0 (set `MinCbcVersion` for a boss that uses them):
  `ExtraTierHealth`, `EliteExtraTierHealth`, `ExtraTierSpeed` and `EliteExtraTierSpeed` are five numbers each (tiers 6-10),
  or null (the default) for the rule; and `ChangeExtraTier(BossExtraTierContext)` is called once for each extra tier after
  CBC has made its model, to change `context.Model` from `context.StepsAbove5`. `AmplifiesExtraTiers => false` leaves the
  abilities as tier 5 has them, for a boss that does it all itself. The website, the setup warnings and the Boss Creator
  cards use the tables' health; the difficulty rating stays an estimate from the rule.
- **Registering never throws.** Mod Helper calls `Register()` at the title screen, which hands the boss to `BossApi.Add`:
  a boss with a bad name, tables, API version or a taken name is logged with its mod's name and left out, and the rest
  load as before. The same boss registered twice does nothing and logs once.
- **Models** are added at the main menu and in each new game model for every registered boss, whether or not it can be
  picked now. One boss that throws doesn't stop the others, and is not available (not in the lists or Random, its setups
  can't be played) until its models can be added (#390).
- **Gildebloon** registers as `GildebloonBoss` through the same path. The unit tests can't load the game, so they register
  a stand-in (`UnitTests/GildebloonStub.cs`) with the same name and rating.
- **`UnitTests/GildebloonGuardTests.cs`** is the ratchet of the epic: the files that still name Gildebloon outside its own
  files are listed there, each slice shortens the list, and it must be empty when the epic is done.

Not in this slice, on purpose: the per-boss *Include* switch (Gildebloon's `IsAvailable` is still the code flag and the
Mod Settings toggle it had), the behaviour hooks (#370), rounds and rules (#371), presentation (#372), and what happens to
a setup whose boss mod is missing (#373).

## The test boss (#369)

`TestBoss/` is the smallest boss mod: `CustomBossChallenge.TestBoss.csproj`, a Melon mod class that does nothing
(`TestBossMod.cs`) and the boss (`TestBossDefinition.cs`: a name, a host, two health tables and two speed tables).
A second boss, `TestBossFull.cs` (#391), uses more of the API: its own models and a minion, its own rounds, a look on the
map, frames after the match and a leak it deals with. `TestBossFullGameTest` plays a match with it, so a change that
breaks these paths fails CBC's quick suite. It has a switch of its own, `CBC_TESTBOSS_FULL`, so other tests' lists don't
have it. It only
builds inside this repository: a boss mod of your own starts from `templates/MyBossMod` ([boss-mods.md](boss-mods.md)).

- It is a mod of its own, built from its own project, which references `CustomBossChallenge.dll` through
  `<Dependencies>CustomBossChallenge</Dependencies>`. `CustomBossChallenge.csproj` removes `TestBoss\**` from its own build, so
  nothing of it is in the released DLL or the Thunderstore package (`thunderstore.toml` only copies CBC's DLL).
- A Debug build copies it to the game's `Mods` folder; a Release build doesn't. If the DLL is left in `Mods` it still adds
  nothing: `IsAvailable` is true only while the environment variable `CBC_TESTBOSS` is 1, which `BossApiTest` sets itself
  for the length of a test.
- `Run-InGameTests.ps1` builds it and starts the game with `--modhelper.only=CustomBossChallenge;CustomBossChallenge.TestBoss;`.
  For a run by hand, add the second name to `--modhelper.only` and build `TestBoss/` first.
- It counts in the source hash on purpose (`Get-SourceHash.ps1`): the API's tests run against it.
- The tests are in `Tests/BossApiTests.cs`: registered and found by name and as its host; only offered while available;
  models with the tables' health and speed; a setup, a share code (`CBC8:`) and a per-tier list that read back by name;
  and a whole custom game with two tiers, won.
- It also settles what the spike left open: **a base class in CBC's own DLL, with the subclass in another mod, is found by
  Mod Helper** (the log says "Added the boss TestBoss of CustomBossChallenge.TestBoss").

- `BossApiRegistrationTest` and `BossApiModelsTest` add stub bosses to a `BossApi` of their own (the stubs implement
  `IBossDefinition`, so Mod Helper never finds them): a good boss, thirteen kinds of broken ones (API version, lowest CBC
  version, tables, names, taken name, host) and one that throws everywhere are refused without a crash and without stopping
  the next, a check that throws means "not available", and a boss that throws while making its models doesn't stop the others.

Not covered here, on purpose: what a boss in the Elite tiers of Advanced Mode or Random does in a played game (the setup
test covers the lists; the games are Gildebloon's tests, #376).

## Behaviour hooks (#370)

A boss runs its own behaviour by overriding hooks on `ModCustomBoss`. All are optional, and called only in a match that has
the boss in it: the boss of one of its tiers, or the setup's boss for a tier that follows it or is Random. A setup's boss
that every tier replaces is not in the match (#423). `Api/BossHooks.cs` is the one place that calls them, from the
game's boss manager patches that were already there: **no boss needs a Harmony patch of its own**, and a match without a mod
boss costs one empty-list check.

| Hook | When |
|---|---|
| `ChangeMatchModel(BossModelContext)` | The game has made the model of a match with the boss, and CBC its own changes: towers or rules for this match only (#401). |
| `ChangeExtraTier(BossExtraTierContext)` | CBC has made tier 6 to 10 of the boss from its tier 5 (#467): change `Model` for that tier. Once for each extra tier, not for tiers 1-5. |
| `OnMatchStart(BossMatchContext)` | A match with the boss starts or restarts. Forget what the last one left. |
| `OnRoundStart(BossMatchContext)` | A round begins (from the boss manager's own `OnRoundStart`, after the boss that comes with it), also when it is played again after a retry. `OwnBoss` is the boss when it is on the map. Since CBC 2.19.0. |
| `OnTick(BossTickContext)` | Every simulation frame of the match, **whichever boss is on the map**, so a boss that was beaten still gets frames to wrap up (Gildebloon pays out its Vault then). `OwnBoss`, `Tier` and `HealthLastFrame` say whether and how its own boss is on the map; `HighestDefeatedTier` and `IsChimps` tell about the match. |
| `OnSpawn(BossTierContext)` | A tier of the boss spawned. Not for a game continued from a save with the boss already on the map: start what the boss needs from `OnTick` when it first sees `OwnBoss`. |
| `OnTierDefeated(BossTierContext)` | A tier was beaten. |
| `OnLeak(BossTierContext)` | A tier left the map with health left: a leak, **not a defeat**. It doesn't count for the victory. This rule is for mod bosses only; the game's own are as they were. |
| `OwnedBloonIds` + `OnOwnedBloonLeaked(OwnedBloonContext)` | The ids of the bloons the boss sends in besides its tiers. CBC leaves the host's boss skin off them, and asks the boss when one leaks. Return true when the boss dealt with it (took cash, say): the lives are held up while the game processes the leak and put back, so it can't end the game. (Tested: the lives are put back and the boss is asked; that a real leak costs nothing is Gildebloon's own finding, docs/gildebloon.md.) |
| `SaveState(BossMatchContext)` | Each time CBC saves the round, for retries and continuing. What it returns comes back as `ResumedState` (below). |
| `OnMatchEnd(BossMatchContext)` | The match is over: the next one is starting (also a match without the boss, a restart or a retry; before its `ChangeMatchModel` and `OnMatchStart`), or the player is back at the main menu. After a defeat it waits for one of those, and closing the game doesn't call it. |

- **Changing a match (#401).** `ChangeMatchModel` is called from `OnNewGameModel`, after CBC's own changes, with the
  match's own copy of the game model, and only for the bosses the setup uses. A restart and Retry Last Round keep that
  model, so the change is there without a new call; a continued game makes a new model. `AddToGameModel` is for adding
  models: it runs on the game's own model and in every custom match.
- **What a boss remembers (retries and continued games).** The game's map save has the bloons and towers, not a boss
  mod's own fields. `SaveState` gives CBC a short string (at most `CbcApi.MaxBossStateLength` characters) which is kept
  with the round, also in `Continue.json`; after Retry Last Round, Retry From Checkpoint or Continue it is
  `BossMatchContext.ResumedState` in `OnMatchStart`, which is null in a new or restarted match. Retry Last Round and
  Continue take the last round saved, Retry From Checkpoint the round the tier on the map arrived on. The round that wins
  the game isn't saved, and a longer string isn't either: the log says so once, and `ResumedState` is null after it. The boss reads it after
  forgetting the last match. Save amounts, not frame numbers or bloon ids, and ignore what can't be read.
- **One context object per hook**, not separate parameters, so a later version can add a field without changing the
  signature a compiled boss mod overrides. New virtual members are binary compatible, so adding hooks doesn't change
  `CbcApi.Version`. The context objects are reused from call to call: don't keep them.
- **No damage hook**, and there never will be: a Harmony patch on the game's damage crashes it natively at the first hit
  (docs/gildebloon.md). `BossTickContext.HealthLastFrame` and `HealthLost` give what the boss lost since the last frame,
  which is how Gildebloon's Skittish and the look's hit animation work.
- **Several mod bosses in a match (#402).** Only one boss tier is on the map at a time, but every boss of the setup is in
  the match from start to end: its hooks run, and the bloons it owns are its to deal with also after it is beaten.
  `BossTickContext` (`OwnBoss`, `Tier`, `Elite`) and `BossFrameContext` (`Tier`, `Elite`) say whether and how this boss is
  on the map. CBC doesn't lay out the bosses' panels: show one only while your boss is there. When two bosses list the same
  owned id, only the one on the map is asked about a leak, or the last of them that was (the first of the boss list before
  that). The log says so, and warns about an owned id that is a boss's tier or doesn't start with the boss's name.
- **A per-frame hook that keeps failing.** `OnTick` or `OnUpdate` that throws 60 frames in a row isn't called again in
  that match. The other hooks still are.
- **Every call is guarded.** An exception is logged once, with the boss's name and the hook, and stops neither the match nor
  the other bosses. Each boss's time per frame is kept in `UpdateTicks` under `Boss <name>`.
- Gildebloon is ported: `Patches/GildebloonPatches.cs` is gone, its brain runs from `GildebloonBoss`'s hooks (the screens' patches, `ChallengePatches` and `RankedVictoryPatches`, wait for #372), and a guard
  test fails if a Harmony patch is named for it again.
- Tests (`Tests/BossHooksTests.cs`): a counting stub gets the test boss's hooks through the `BossHooks.Override` seam, so a
  real game of the test boss runs through them without a second boss on the list: a whole game, hooks that throw, a leak,
  and a match without the boss.
- **Random:** a tier the game picks at random is resolved before the game starts (`BossGameLauncher.Resolve`), so the hooks of
  the boss it picked are in the match like any other.

**What a boss does from a hook (2.19.0).** The first boss mods had each written the same things by hand: a shield, a
slower boss, a dash that stops before the exit, a slower tower, a count of their minions, cash taken and given back, the text
for `SaveState`, and a panel. Those are in the API now, by these rules:

- **One base, `BossContext`.** 2.18.0 had the helpers on some contexts and not on others, so a boss could freeze from `OnTick`
  and `OnSkull` but not from `OnSpawn`. The members that were there in 2.18.0 stay declared on their own context, as `new`
  members that call the base: a compiled boss mod names the class a member is declared on, and one with `MinCbcVersion` 2.18.0
  has to run on that version too.
- **No new type in the signature of a virtual member**, and an overload instead of a new optional parameter (#513): both keep
  a compiled mod running.
- **CBC takes back what it gave.** Every effect with a time ends when the time is up, with the tier and with the match, and is left
  out of the round's save. A shield without a time is kept, as the game saves it with the boss.
- **A shield is in the boss's own health**, after the match's Boss Health setting. The game scales a new armour layer by that setting
  itself, so CBC sets the amount after it has.
- **What comes later belongs to the boss that asked.** `After` and the rings of `ShowRing` go with the boss body that was on the map
  when they were asked for, so an attack never lands after its boss is beaten, and never from the next tier. Neither is saved.
- **Two ways of not being hurt.** At a skull the game puts a mutator on the boss, and `MakeInvulnerable` sets the boss's own
  `isInvunerable`, so the two never end each other. `SetInvulnerableAction.isInvulnerable` says nothing about now: it is true for an
  action that turns it on, whether it has or not.
- **The game's sounds and effects have names of the mod's making.** A tower's `SoundModel` has a name, a bloon's sound has none, and
  an explosion's `EffectModel` is called "". `PlaySound` and `ShowEffect` call those after the behaviour that has them, and the
  console lists them, so a boss needs neither an asset's GUID nor a Unity project.
- **`BodyColours` paints the game's own materials** of the host while the boss is on the map, not copies on each part of the body: the game
  puts its materials back whenever the boss is hurt, comes or goes. The materials it may paint are named after the host, so the
  sticky bombs and drones that hang on every bloon are left alone. They are given back when another boss comes or the match ends.
- **A `BodyModel` is not a part of the game's display.** It is an object that follows it: the game uses a display again for the next
  bloon, and takes it away at once when the boss is beaten. The host's body is kept from being drawn with `forceRenderingOff`, as its
  animations turn `enabled` back on.
- **It is read from glTF and not from an asset bundle**, because the game crashes when it loads a mesh from one, and Blender writes glTF by
  itself. The game's own shaders can't be had for a mod's model: the light is worked out for each corner for twelve ways to face
  (`ToonShade`) and looked up in a small picture with three bands for each colour. So a wing that turns keeps the light it has at rest.
- **Skeletons are refused, not ignored.** A skinned mesh without its skeleton would stand there in a pose nobody made.
- **A boss's `Music` takes the place of its host's right after the game has started that.** The game finds a track by its name in the
  jukebox, where a mod's file isn't, so the clip can't be given to it beforehand. It must stop what is heard first: the game ignores a
  new track while one is playing. How long the track is, is told to the game as well, which starts it again after that. Test it with
  sound: with `--modhelper.noaudio` a wrong order isn't noticed.
- **A mark on a tower paints the tower's own outline**, with a property block that is taken off again: the game uses the body again for the
  next tower. There is one mark for each tower, whichever boss put it there, so two bosses never leave each other's colour behind.
- **`ShowEffect` is in the game's category for effects**, which a player can turn down or off. `ShowRing` and `Panel` aren't: they say
  something the player must know.
- **Abilities (#448)** are a list of a condition and a method, in `OnMatchStart`. They have no format of their own to save or load: a
  boss is code, and what the two boss mods repeated was timers and flags, not the attacks.
- **The list of members.** `Api/Members.txt` has every member and the release it came with, written by
  `.github/scripts/Check-ApiMembers.ps1 -Update` from the documentation's "Since CBC x.y.z". The build fails when a member is gone or a
  new one doesn't say its release, and CBC compares a Debug-built boss mod with it to say when its `MinCbcVersion` is too low.

## Rounds, problems and Random (#371)

**Rounds.** A boss mod can bring its own rounds with `ModCustomBoss.RoundSetJson`: the text of a round set in the game's
JSON format (CBC's `Config/RoundSets/*.json` show it), usually an embedded resource of the mod's own DLL. The set is
called by the boss's name in lower case, and is used wherever the game would use the host's boss event rounds: normal
games, and CHIMPS when the setup asks for the boss's own rounds (`ChimpsRounds.Own`). The CHIMPS events' own rounds, and
Apopalypse's random rounds (#354), are as they were: a boss's set is not merged into them. A boss that gives no rounds
plays its host's. Details:

- The set is read when the boss is added: one that can't be read, or has no rounds, **refuses the boss** (it would fail in
  a match). It is asked for again when the rounds are needed, so what it gives can change; a provider that throws then means the
  host's rounds (text that has become unreadable since is not guarded).
- A name that is the name of one of CBC's own round sets (the CHIMPS events') is refused as a boss name.

**Problems.** `SetupProblem(BossSetup)` says what is wrong with a setup that has the boss, as text for the player. It is
asked whether or not the boss is available. A boss that isn't available stops the setup from being played, loaded or
pasted: with the boss's own text when `SetupProblem` has one,
otherwise with CBC's general text that the boss isn't available and its mod may be missing or
switched off. A check that throws blocks the setup too, and is logged. Every place that starts or loads a setup (Play,
pasting a code, loading a saved setup, the unfinished game) goes through `BossApi.ProblemOf`.

**Random.** `RandomWeight` (default 1, 0 to keep the boss out, at most 10) is how many times Random picks the boss to the
game bosses' one. Only the draw uses the weights (`BossList.RandomPool`); the pickers list a boss once. Gildebloon stays
in Random. The website never picks mod bosses.

Random doesn't draw a boss into a setup it refuses (#405). When a game starts, each Random tier asks `SetupProblem` with
the setup as it would be with each boss it could draw there, tiers before it picked and tiers after it still Random. The
Challenge Editor's Random button draws a refused setup again, and after a few tries from the game's bosses only. The game's
bosses have no check, so there is always a boss left. A setup that is still refused once Random has picked (a boss that
objects to something no draw changes) doesn't start, and the player gets the boss's text.

**Difficulty rating** was done in #368 (`DifficultyWeight`, `SkullWeight`, own skulls); a boss that says nothing counts as
an average boss.

**Ranked.** Not touched: custom games are never ranked, whatever boss they have. The screens that name Gildebloon belong to
presentation (#372).

**Tests.** `BossApiRoundsTest` (in game, no match): host fallback, own rounds, CHIMPS, Apopalypse, rounds that change.
`BossApiRegistrationTest`: unreadable rounds, weights and problems with stub bosses. Unit tests: the registry's weights,
round set names and failures.

## Presentation (#372)

A boss shows itself through optional members of `ModCustomBoss`; a boss that says nothing looks like its host, which is
the test boss's case. Every call is guarded like the hooks: an exception is logged once for the boss and the call, and
stops neither the match nor the other bosses.

- **Portrait and icon:** `PortraitSprite(elite)` and `HudIconSprite(elite)` give a sprite (a texture GUID, e.g.
  `ModContent.GetTextureGUID<YourMod>("Portrait")`: only the boss's own mod can find its textures). CBC shows them in the
  Boss Creator, the tier picker, the boss panel and the end screens; null, nothing or an exception means the host's.
  The buttons, the Boss Creator row and the secret die (`MixedBosses.IsSecret`) stay CBC's, so a Random boss is a die
  until it arrives whatever its portrait is.
- **Map look:** `ShowMapLook(context)` puts the boss's look on the map and switches the host's effects off (the context has
  them); return true. Returning false, the default, leaves the host's effects as a game boss has them. `HideMapLook()` is
  called for every mod boss that isn't the one the map shows, so one boss's look never stays under another's.
- **Per frame:** `OnUpdate(context)` runs once per frame of the game's update, for the bosses the match has in it only. Return
  true while something of the boss is still on screen (a payout in flight, a look on the map): it then gets frames after the
  match, with `InMatch` false, until it returns false, so it can put everything away. Each boss's time is counted under
  `Look <name>`; keep it cheap and don't allocate.
- **Loading:** `OnMainMenu()` is called for every added boss when the main menu is up, **the only safe time to load a bundle,
  a mesh or a texture**. Loading during a match crashes the game. Keep what was loaded.
- **Screens:** CBC puts the boss's name and portrait on the defeat and victory screens, then calls `OnDefeatScreen` or
  `OnVictoryScreen` for anything more.
- **Texts:** a boss keeps its own texts in its own mod, as Mod Helper localization keys (`ModContent.Localize<YourMod>`) with
  its own `Localization/<Language>.json`; CBC doesn't translate them. `CbcText.Shape(text)` gives them the Arabic shaping the
  game's own texts have: put a text on screen as `CbcText.Shape(key.Localize())`. CBC's own `.T()` shapes only CBC's keys, so
  in Arabic another mod's text comes out backwards with it.
- **Random and mystery:** nothing to do: a mod boss is picked by Random with its weight (#371) and kept secret like the
  game's.

**Tests.** `BossApiLooksTest` (no match): host fallback, own portrait and icon, a throwing look logged once, the frames of a
match, lingering while busy, the map look. The Gildebloon tests check what its visuals show; their screenshots can't be
taken in a headless run (the game gives an invalid texture), so they were not compared picture by picture.

## Saves, share codes and a missing boss mod (#373)

**Decision (the owner, on #363's three options): keep the name and block Play.** A boss whose mod isn't installed keeps its
name everywhere, the setup can't be played, and the player is told which boss is missing. Falling back to the host would change
the setup's meaning (another boss, other health) and its share code; refusing alone would lose the setup.

- **A placeholder for every name that is read.** When a setup is read from a file, a code or a tier list and a name is not a
  boss anyone registered, `BossRegistry.Resolve` makes a placeholder for it: a mod boss with that name that is never available
  (`BossList.IsMissing`). It is stored by name like any mod boss, so the file or code is written back as it was, and no path
  has to know the difference. The placeholders are made where names are read: `BossNameConverter` (the boss of a setup) and
  the tier list's tokens (`TierBossMath`). A name that no boss can have (empty, digits first, ending in a digit, "Random", ...)
  is still dropped, and a tier token that is no name follows the setup's boss as before.
- **The mod can come later.** Files are read before the boss mods register (the last setup, an unfinished game), so a boss
  that registers under the name of a placeholder takes its place **under the same value**, as an ordinary boss. Another mod
  with that name is refused as before.
- **Where it shows.** Play, loading a saved setup, pasting a code, the last setup and the unfinished game all go through
  `BossApi.ProblemOf`, which says "this setup has the boss X, which isn't available; its mod may be missing or switched off".
  The text names the boss and not the mod: a file or a code holds only the boss's name. The Boss Creator's lists never offer a
  missing boss, Random never picks one, and a missing boss's portrait and icon are CBC's generic boss icon, not its host's,
  so nobody takes it for another boss.
- **The last setup isn't lost.** A last setup that can't be played makes the Boss Creator start from the defaults, and the
  editor writes the last setup again at its first change. Before that the setup is put among the saved setups
  (`BossMode.KeepUnplayable`), unless a setup by that name is there already or the list is full.
- **Share codes.** `CBC8:` means "may hold a mod boss"; there is no prefix per boss. A code with a name nobody knows reads and
  writes back to the same code, and the website reads it the same way (#374: `web/test/option-cases.json` is read by both).
  A name nobody registered is kept as it was written on the website, but the mod keeps the casing it read first
  (`Mk2boss` after `Mk2Boss` is the same boss and writes `Mk2Boss`), so the two agree on every code that holds one casing of a
  name; the website, which registers the bosses it has files for, writes those in their own casing too. Names may hold digits (`Mk2Boss`) as long as the last character is a letter.
- **Older builds.** A saved setup is a code, so a release that reads `CBC8:` as too new keeps it. The last setup and an
  unfinished game are JSON files with the boss's name in them, which the released builds (2.16 and before) can't read as an
  unknown enum name: they treat the file as unreadable and the next save overwrites it. Nothing in the new files can be
  read as another boss by them.
- **Tests.** `UnitTests/MissingBossTests.cs` (placeholders, adoption by the same value, files, tier tokens, version 8) and the
  in-game `BossApiMissingTest` (Play's message, a code reading back to itself, the last and the saved setups).

## The website and the share-code package (#374)

The website and `@cbc/share-code` know no mod boss by name. Three layers:

- **Any name round-trips.** `isBossName` (the package's port of `BossRegistry.NameProblem`) decides which names a boss can have.
  The `Boss` option, the tier tokens and `bossOf` keep such a name as it was written, a setup with a boss outside the game's
  seven is a `CBC8:` code (`usesModBoss`, like `BossOptions.UsesModBoss`), and the Studio shows the boss by its name with a
  "Needs a boss mod" warning and no numbers. `web/test/option-cases.json` holds the cases both sides must read the same (digits
  in a name, 32 and 33 letters, `Random`, a CHIMPS round set's name, ...).
- **A boss mod writes a data file.** `Api.Testing.BossWebData.Of(boss)` makes the JSON the website reads (name, host, mod, minimum CBC
  version, `hidden`, badge colour, display name, link, portraits, rating, and health, speed and skulls for the five tiers, normal and Elite); a boss's skulls
  are evenly spaced, as many as `OwnSkulls`. `WebsiteHidden`, `WebsiteColour`, `WebsiteDisplayName`, `WebsiteLink` and `WebsitePortraits` on `ModCustomBoss` are the
  things the file has that nothing else says. Gildebloon's file is written by its own mod's test
  (`GildebloonWebDataTest`, with `CBC_WEB_DATA`), which otherwise checks that the committed file here is what the mod gives.
  `BossWebData` is in `Api.Testing` (#375, #398): a boss mod's own test calls `BossWebData.Of(boss)`
  to compare with its committed file, or `BossWebData.WriteTo(folder, boss)` to write it.
- **The site lists the bosses it has a file for**: `web/src/data/modbosses/<name>.json`, merged into `GAME.bosses` and registered
  with the package (`registerModBoss`) so the difficulty rating uses the boss's own numbers; a boss nobody registered rates as
  an average one. A hidden boss is only in the Studio's boss row with `?experimental=<name>` in the address, also on the dev server.
- **Breaking in the package (0.2.0):** `MOD_BOSSES`, `KNOWN_BOSSES` and `usesGildebloon` are gone; use `isModBoss`, `usesModBoss`
  and `registerModBoss`.
- **Tests.** `web/test/modbosses.test.ts` (the files' shape, and that no site code names a boss), `web/test/gildebloon.test.ts`,
  the in-game `BossApiWebDataTest` and `WebDataTest`.

## Testing a boss mod in the game (#375)

A boss mod tests itself with CBC's tools, and its tests are not part of CBC's suite.

**What an outside author gets (#403):** `BossModTest`, which is in the released DLL, and `Run-Tests.ps1` in
`templates/MyBossMod`, which they copy with the template ([boss-mods.md](boss-mods.md#testing-in-the-game)).
`Run-InGameTests.ps1`, `tools/BossModTests.targets` and `Get-SourceHash.ps1` below are this repository's own: no release
has them. A mod built next to a CBC source checkout can use them, and the template does (#502): its `.csproj` imports the
targets when the checkout is there, so a full run of `Run-Tests.ps1` writes a receipt, and without it none.

- **Write the tests** as `ModTest` subclasses that inherit `CustomBossChallenge.Api.Testing.BossModTest` instead of `ModTest`.
  It gives each test what CBC's own have: temporary stores for the player's files, the language and speed switches, the
  `CBC_SUITE` / `CBC_TESTS` selection, and helpers (`LoadIntoGame`, `ToMainMenu`, `WaitFor`, `WaitForPopup`, `Skip`, ...).
  `StartBossGame(setup, change)` starts a match with the setup you give it, e.g. `new BossTestSetup(boss.Boss) { Tiers = 2 }`.
  `OpenBossCreator()`, `CreatorShowsBoss(boss)` and `PickBossInCreator(boss)` open the Boss Creator as the player does and ask whether
  your boss has a button there and whether clicking it puts it in the setup (since CBC 2.18.0); `Screenshot(name)` photographs it in a windowed run.
  `BossEventRounds = true` plays the boss's own rounds (`RoundSetJson`), or its host's when it brings none (#410).
  `TestBoss/TestBossGameTest.cs` is the smallest example.
- **Mod Helper runs one mod's tests per game start** (`test mod <ModName>`), so a boss mod's tests are never inside CBC's run.
  `.github/scripts/Run-InGameTests.ps1 -Mod <ModName>` starts the game for that mod; without `-Mod` it runs CBC and the test
  boss in turn, so the test boss's tests are part of CBC's quick suite.
  `-Mod` loads only CBC and the mod named (`--modhelper.only`), so the mod's own dependencies must be listed in its
  `<Dependencies>`.
- **A receipt per mod.** Import `tools/BossModTests.targets` in the mod's csproj, after `btd6.targets`: a Debug build then
  carries the source hash, commit and repo folder, and the run writes `TestResults/ingame.json` in the mod's repository
  (`CbcReceipt` changes the path, `CbcRepoRoot` the folder). `Get-SourceHash.ps1 -Root <repo>` is the same fingerprint
  CBC uses. `modVersion` in the receipt is the assembly's version, so a mod gives its assembly `ModHelperData.Version`, as the
  template's `ModMain.cs` does.
- **Checking it before a release** is for the mod's own `Check-Release.ps1`, which the template has
  ([boss-mods.md](boss-mods.md#building-and-releasing-on-github)); the one in this repository checks CBC's version and
  CHANGELOG. The release makes the hash with `Get-SourceHash.ps1` from CBC at the mod's `MinCbcVersion` tag, so **a change to
  what that script counts** makes the receipts of mods tested next to a newer checkout fail: say so in the CHANGELOG.
- **Selecting tests.** `CBC_TESTS=<class names>` matches by class name in every mod, so give your classes names that start
  with the mod's (`GildebloonFightTest`, not `FightTest`). A name the test boss or CBC also has runs in both.
- **A game that hangs.** A test's time limits are checked between frames, so a frame that never ends (a flood of bloons at
  0 fps, the strong test tower on some maps) used to hang the run for good. In a batch-mode game (what
  `Run-InGameTests.ps1` starts) every step of a test is a heartbeat, and after `CBC_WATCHDOG_SECONDS` without one (180 by
  default, 0 turns it off; it also works in a game that isn't batch mode when set) the log says what the test did last and
  the game ends, so the run reports "the run didn't finish" and the next language or test goes on.
- **Pure code** (math, parsing) is better as unit tests in a plain xunit project. Link the files the way
  `UnitTests/` links `Shared/`, and keep what needs the game apart.
- **Proof.** A throwaway mod outside this repository (a `ModCustomBoss`, a `BossModTest` that starts a match with it, the
  targets import) ran with `Run-InGameTests.ps1 -Mod ThrowawayBoss -Tests ThrowawayBossTest`: one test passed and the
  receipt was written to the throwaway mod's own `TestResults/ingame.json`.
- Moving Gildebloon's own tests out of CBC, and measuring the suite's time again, is #376.

## What a boss mod can rely on (#389)

**`CustomBossChallenge.Api` and `CustomBossChallenge.Api.Testing` are the API.** Everything else in CBC, public or not,
can be renamed or removed in any release without the API version saying so. A boss mod's released DLL should use only
these two namespaces. Gildebloon checks its own with `tools/check-cbc-surface.ps1`.

- **The match** comes with the hooks: `BossMatchContext`, `BossTickContext` (with `HighestDefeatedTier` and `IsChimps`)
  and `BossFrameContext` (`InMatch`). A boss only gets them in a match whose setup uses it, so it need not ask.
- **The boss itself:** `ModCustomBoss.Boss`, `IsRegistered`, `TryParseModelId` (is this bloon one of my tiers, Elite,
  which tier), `ModelId`, `HostModelId` and `SkullsOf`.
- **The setup** is a `BossSetup` (#397), from `SetupProblem` and the match's contexts (`Setup`): `Tiers`, `IsChimps`,
  `Uses(boss)`, `BossOf(tier)`, `IsElite(tier)` and `IsRandom(tier)`. CBC's own `BossOptions` is not part of the API.
  Random asks `SetupProblem` before it draws a boss (#405), so it is asked about setups that are never played.
- **Don't use CBC's `const`s outside the two namespaces**: they are copied into the boss mod when it is built, and leave
  no reference a check could find.
- **A boss mod's tests** may need more of CBC than `Api.Testing` (Gildebloon's do), which nothing promises to keep. Leave
  the tests out of the Release build, so a change inside CBC can't break a released mod:
  `<Compile Remove="Tests\**" />` when `Configuration` is `Release`. The released DLL is then not the very one the tests
  ran on, so try a Release build in the game before releasing it.

## Gildebloon is its own mod (#376)

Gildebloon moved to its own repository, `pedersebastian/Gildebloon`, and CBC's source no longer names it
(`UnitTests/GildebloonGuardTests.cs` has an empty list). The sections above that speak of it as part of CBC describe how
the API grew.

- **What the move needed made public:** `BossScreen` (the map's root, the Ambient Map Effects setting, the place under the
  game's lives and cash), `CbcApi.BossSkinMutator` (like `BossScreen.LeftHudPath` a property and not a `const`: the game controls the
  value, so a boss mod must read it from the installed CBC), and for tests `FullSuiteOnlyAttribute`,
  `TestUtils` and `ScreenshotTour.Capture` (both in `CustomBossChallenge.Tests`, outside the API: nothing promises to keep
  them) and, on `BossModTest`, `LoseAndOpenDefeatScreen`, `MakeStrong`,
  `PlaceStrongTower` and `FrameTicks`.
- **The experimental flag and the *Include Gildebloon* setting are gone**, so an installed boss mod's boss is offered. CBC has
  no per-boss *Include* setting (decided by the owner): removing the mod is how a boss is turned off.
- **The website's data file stays here** (`web/src/data/modbosses/gildebloon.json`); the mod's `GildebloonWebDataTest`
  writes it with `CBC_WEB_DATA`.


## Usability review before 2.18.0

A review of the API from an outside author's side (2026-12-09): a throwaway boss mod was made from the template and
[boss-mods.md](boss-mods.md) alone, with a minion, a per-frame behaviour, a saved state, a setup check and a text, and its
problems were fixed before the API is released. As nothing was released yet, the API version stayed 1.

- **Every hook's context has `Setup`** (it was only on the match and model contexts, while boss-mods.md promised it in all),
  from `ChangeMatchModel` to `OnMatchEnd`; `OnUpdate`'s is null outside a match, and the map look and end screens have none.
  The contexts' members all have documentation now.
- **Nothing in the API's documentation points out of it.** `CbcApi.MaxRandomWeight`, `CbcApi.NameProblem`, `CbcApi.NameOf`,
  `CbcApi.HostOf` and `CbcApi.IsModBoss` replace what was only in `Config` (a mixed setup's `BossOf(tier)` could not be named), and the
  rating's scale is written out with the game's bosses' numbers.
- **`ModCustomBoss.RegistrationProblem`** says why a boss wasn't added, so a test can show it instead of "see the log".
- **The released `CustomBossChallenge.xml` has only the API.** `tools/Filter-ApiDocs.fsx` keeps the public and protected
  members of `Api` and `Api.Testing`, read from the DLL's metadata; `tools/ApiDocs.targets` runs it on Release builds and
  `build.yml` checks the file. Debug builds keep everything.
- **`Api.Testing` grew what a boss mod's tests had to take from CBC's insides:** `StartBossGame` refuses a setup Play would
  refuse (`SetupProblemOf`, `BossTestSetup.IgnoreProblem`); `Chimps` and `TierBosses` on `BossTestSetup`; `StartRound`,
  `WaitForTier`, `BossOnMap`, `TierOnMap` and `PlayToVictory`; `RetryLastRound`, `ContinueSavedGame` and `SavedBossState`
  for `SaveState`; `HookCalls`, `HookErrors` (a test fails by itself when a hook threw, unless it sets `ExpectsHookFailures`) and `Screenshot`. `CBC_TRACE_HOOKS=1` logs each hook's first call in a match (`HookTrace`), `=2` also times them and logs a line per boss every 10 seconds.
- **Docs and template:** the full `using` lines, the difficulty table, the order of the hooks, localization keys with the
  mod's name in front (`MyBossMod-Key` in `Localization/<Language>.json`), `SpawnBloons`' spacing, the Debug DLL that stays
  in `Mods`, and the template's `Localization/English.json`, `SetupProblem` and `MyBossModSetupTest`.
- **Left for the release:** nothing in the API. Gildebloon asks for CBC 2.18.0 in its `MinCbcVersion` and `thunderstore.toml`.
