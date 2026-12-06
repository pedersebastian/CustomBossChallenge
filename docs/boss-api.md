# Boss API (#363): design notes and findings

How other mods add bosses to Custom Boss Challenge (CBC). The work is split into the sub-issues of #363 and goes into the
branch `boss-api` (CONTRIBUTING.md, "The boss API branch"). This file grows with each of them: it ends as the guide for
boss mod authors. For now it holds what the spike (#367) found, and the decisions that follow from it.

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
  dependencies, so a mod manager installs it.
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
- **Do not use `const` for the API version.** A `const` is copied into the boss mod when it is built, so it would always
  say the version it was built against. Use `static readonly` (or a property), and put the lowest version in the boss mod as
  its own `const` to compare with.

### 6. Ids

- A mod boss is a `BossType` value the game doesn't use (the branch's Gildebloon is 100, and works: "Own boss type works",
  docs/gildebloon.md). The game only gets the host's boss data and the model ids, never the number.
- Everything stored uses names (`BossNameConverter`, tier tokens, share codes, `BossOptions.BossIdOf`, the game's
  `bossBloonType`), so numbers can be handed out at load, in registration order, and never saved. Start well above the
  game's seven (0-6), for example at 1000, and test that no file or code holds a number (#368).
- Where the game or CBC meets a number it doesn't know, `BossHud.HudIcon` falls back to `MissingSprite`: every `switch` on
  `BossType` in CBC needs a look when the registry is introduced (`DifficultyRating`, `BossHud`, `BossEditorSection`).

## Decisions

1. **The API types live in `CustomBossChallenge.dll`**, in the namespace `CustomBossChallenge.Api`. The spike shows no need
   for a separate DLL, and a boss mod can't run without CBC anyway. The pure parts (registry, names, ids) stay in the files
   `Shared/` builds, free of the game's types, for the unit tests.
2. **Discovery by `ModContent`** (`ModCustomBoss : NamedModContent`), not an explicit `Register` call. The registry reads
   `ModContent.GetContent<ModCustomBoss>()` at the main menu, and again whenever a boss shows up late. Fallback in 2 above.
3. **The stored name is the plain name** (`Gildebloon`), as in the `CBC7:` codes the branch writes. Two bosses with the same
   name: the second is refused and logged with its mod's name. Names compare without case but are kept as written.
4. **A boss mod references CBC with `<Dependencies>CustomBossChallenge</Dependencies>`**, and declares
   `[assembly: MelonAdditionalDependencies("CustomBossChallenge")]` and the Thunderstore dependency
   `pedersebastian-CustomBossChallenge`. The API version is `static readonly`, and a boss states the lowest it needs.

Left open on purpose, for the owner: what happens to a setup whose boss mod is missing (#373), and where Gildebloon's mod
lives (#376).
