<h1 align="center">
<a href="https://github.com/pedersebastian/CustomBossChallenge/releases/latest/download/CustomBossChallenge.dll">
    <img align="left" alt="Icon" height="90" src="Icon.png">
    <img align="right" alt="Download" height="75" src="https://raw.githubusercontent.com/gurrenm3/BTD-Mod-Helper/master/BloonsTD6%20Mod%20Helper/Resources/DownloadBtn.png">
</a>
Custom Boss Challenge
</h1>

A Bloons TD 6 mod that adds a **Boss Creator** to the main menu: the game's own Challenge Editor, extended with
boss options. Make the boss faster or tankier, move or remove its skulls, play anywhere from 1 to 10 boss tiers on the
rounds you choose, and combine it with every rule the Challenge Editor already has. Ranked play, the weekly Boss
Event and your Boss Challenge records and saves are never affected.

**Website:** [pedersebastian.github.io/CustomBossChallenge](https://pedersebastian.github.io/CustomBossChallenge/),
where you can read a share code and see the whole setup without the game,
[compare two setups](https://pedersebastian.github.io/CustomBossChallenge/compare.html) side by side, or
[make and change a setup](https://pedersebastian.github.io/CustomBossChallenge/studio.html) and copy its code. It also
lists the [boss mods](https://pedersebastian.github.io/CustomBossChallenge/boss-mods.html) others have made.
To build your own tools for share codes, see the [share-code package](web/packages/share-code/README.md).

![Boss Creator](docs/boss-creator.jpg)

## Features

- **Boss Creator button** with the mod's logo on the main menu, just below the event buttons on the right.
- **The real Challenge Editor** with everything it normally has: map, difficulty, game mode, starting cash, lives
  and rounds, special conditions, tower restrictions, bloon sliders and modifiers.
- **All Fortified** among the editor's own modifiers, next to All Camo and All Regrow. The game has the rule but
  the vanilla editor doesn't offer it; it is only added in the Boss Creator. All three modifiers also reach the bloons
  a boss spawns, like Bloonarius's.
- **Boss section** at the top of the editor:
  - Pick any boss (Bloonarius, Lych, Vortex, Dreadbloon, Phayze, Blastapopoulos, Diamondback) and toggle **Elite**.
    The small **i** on a boss's icon tells what it does and what counters it, also in Advanced Mode's picker (#305).
  - **Advanced Mode**: choose the boss of every tier, for example Bloonarius on tier 1 and Lych on tier 2, Elite or
    not, or Random (see [Advanced Mode](#advanced-mode)).
  - **Tier Preview**: a card per tier with the round it arrives on, its speed and its health, orange with ▲ where
    it is harder than the normal game and blue with ▼ where it is easier.
  - **Difficulty**: 1 to 10 stars under the Tier Preview, a rough estimate of how hard the setup is from its bosses,
    tiers, rounds, skulls, map and rules, to compare setups. The website shows the same stars.
  - **Boss Speed** and **Boss Health** sliders, using the game's own boss multipliers (the same ones Ninja Kiwi uses
    for weekly events such as "Vortex at 150% speed").
  - **Boss Tiers** from 1 to 10. Tiers above 5 are copies of tier 5, each with ×1.5 the health of the tier before
    (tier 7 has ×2.25 of tier 5, tier 10 ×7.59), and a look of its own (see [Tiers above 5](#tiers-above-5)). With
    fewer than 5 tiers, beating the last one wins the game.
  - **Speed per Tier** and **Health per Tier**: make every tier faster and tougher than the one before it, on top of
    the game's own steps (or easier, below 0). The steps add up evenly: +100 % health makes tiers 2-5 ×2, ×3, ×4
    and ×5.
  - **Spawn Rounds** for every tier (default 40, 60, 80, 100, 120, then every 20 rounds), set evenly with the
    **First Boss Round** and **Rounds Between Tiers** sliders or typed one by one.
  - **Boss Event Rounds** (#80): play the rounds of the official boss events for your boss instead of the normal
    rounds, in every game mode. In the events the tiers arrive on rounds 40, 60, 80, 100 and 120 with bloons made
    for them; with other Spawn Rounds those rounds move with the tiers. In Advanced Mode (#84) every tier arrives on
    the round made for its own boss. In CHIMPS (#139) the tick is a dropdown: you play the rounds of the newest CHIMPS
    boss event (Diamondback, 2026) or the earlier ones (Bloonarius and Dreadbloon), the same for every boss. Neither
    set is simply harder (#157): the newest have no regrow but denser rounds with more raw RBE, a check of your damage
    most of all on rounds 41 to 120; the earlier ones have regrow, camo regrow and DDTs (rounds 85, 87 and 93) spread
    over longer rounds, a check of your detection. The rounds made for the bosses are nearly the same, wherever your Spawn Rounds put them. The **i** next to the dropdown
    explains this in the game, and the **CHIMPS Throwback** example plays the earlier ones. You can also pick the boss's own event rounds, like in the other modes. The mod brings
    the CHIMPS round sets along, since the game only gets them during an event: from
    [Blooncyclopedia](https://www.bloonswiki.com/Stats:Bloons_TD_6/Roundsets/chimpsbloonarius) and
    [BTD6 API Explorer](https://github.com/HalfHydra/BTD6-API-Explorer).
  - **Skulls**: keep the vanilla skulls, space any number evenly across the health bar, or place them at exact health
    percentages. Works for every boss and Elite tier (Lych uses its ethereal thresholds).
  - **Max Paragons**, the paragon limit events use, from 0 to Unlimited.
- **Free retries**: after losing, retry the last round or go back to the round the current tier arrived on, as often
  as you like and without Monkey Money. Your own Boss Challenge saves are never touched.
- **Continue after closing the game**: a custom game is kept after every round, so closing the game or a crash never
  loses a long run. Press **Boss Creator** on the main menu and choose **Continue** to pick it up on the round you left,
  free retries included. It is kept in `BloonsTD6/UserData/CustomBossChallenge/Continue.json`, separate from the
  game's own saves, and replaced when you win, restart or play a new custom game. If a BTD6 update means it can't be
  continued, Boss Creator says so once and offers **Load Setup** to play the same setup again from the start.
- **Boss DPS and time left** (#86): press **Boss DPS** under the boss's health bar to see how much health it loses per second,
  over the last 10 seconds, and how soon it is dead at that pace. The game remembers whether you left it open. Turn off
  **Show Boss DPS** in Mod Settings if you don't want it at all.
- **Statistics after the game** (#72): the victory and defeat screens of a custom game show the round each tier arrived and
  was beaten on, how long it was alive and the lives you had left, with how many you beat, your retries and the time you
  played.
- **Ranked practice** (#83): turn on **Show Ranked Stats** in Mod Settings (Mod Helper's settings for Custom Boss
  Challenge) to race a setup the way the ranked boss events are scored. A panel under your lives and cash shows the
  time, which is how long the bosses were alive, added up, as the events count it, the penalty the events add when a
  round without a boss drags on past its grace time (10 s + 0.25 s per round after its last bloon comes), and the
  upgrade tiers and cash you used, which Least Tiers and Least Cash events count. When you win, the victory screen also shows the total, next to the time of
  every tier in the statistics. Free retries and Continue keep the time right, as the game saves it. It is off by default, and custom games
  stay unranked.
- **Your setup in the Rules panel** (#140): in a custom game, the pause screen's **Rules** button shows what you
  play against, also after loading a share code or continuing a game. The Boss Creator's sliders are rows of the
  **Modifiers** list after the game's Boss Health and Boss Speed. The **Rules** box shows the rest with the game's
  look, after the game's own rules: the boss with its portrait, Boss Event Rounds in CHIMPS
  (in other modes the game's own Custom Rounds says it, like in a boss event), the tiers as the Tier Preview's
  cards with the round each arrives on (in Advanced Mode with each tier's boss), and the skulls on a health bar like
  the Skull Preview. A boss picked at random shows as a die until it arrives.
- **Translated** into every language BTD6 supports (English, Arabic, Chinese Simplified and Traditional, Danish,
  Dutch, Finnish, French, German, Italian, Japanese, Korean, Norwegian, Polish, Brazilian Portuguese, Russian,
  Spanish, Latin American Spanish, Swedish, Thai and Turkish), following the game's language setting.
- Every boss option has an **info button** (the "i" on its icon) that explains what it does.
- **Reset and undo**: every boss option has a reset button that puts it back to its default, and **Reset Boss
  Options** at the top of the Boss section puts all of them back (after asking) without touching the Challenge
  Editor rules. Ctrl+Z, or the **Undo** button next to it, undoes the last change, to the boss options or to the
  Challenge Editor rules (map, difficulty, cash, lives, towers, modifiers, ...), up to 20 steps, and Ctrl+Y,
  Ctrl+Shift+Z or the **Redo** button redoes it; a pasted,
  loaded or random setup is one step, so an accidental Paste can be undone. The challenge name isn't undone. The
  editor's own Undo button still goes back to how the setup was when you opened it, and Ctrl+Z brings your changes
  back.
- **Past Events** (#146): every official Boss Bloon Event since July 2021 in a list of its own, with a search and
  filters for the boss, the year and the mode. Open one, normal or Elite, to play it with its own rules (see
  [Past events](#past-events)). New events show up without an update of the mod, and the
  [website](https://pedersebastian.github.io/CustomBossChallenge/past-events.html) has the same list.
- **Play** starts the custom boss game straight from the editor.
- **Share Code**: copy a whole setup as a short text code and paste codes others share.
- Your **last setup is remembered** between sessions.
- **Keyboard**: Ctrl+C and Ctrl+V copy and paste a share code, Ctrl+S saves the setup, Ctrl+Enter plays, Ctrl+Z
  undoes and Ctrl+Y (or Ctrl+Shift+Z) redoes (Cmd on a Mac). Tab and Shift+Tab move a yellow frame through the Boss section: every boss, Elite,
  every slider, the text fields, the lists and the buttons, up to Play. Once something has the frame, the up and
  down arrows move it too. Left and right change what has the frame
  (a slider step or the next option in a list), Enter or Space press it, which also picks a boss, and Delete or
  Backspace put it back to its default. In a text field, Enter
  applies the value and moves on, and Esc cancels the edit instead of leaving the Boss Creator; while you type,
  Ctrl+C and Ctrl+V copy and paste text as usual.

![Boss options](docs/boss-options.jpg)

![Info popup](docs/info-popup.jpg)

![All Fortified among the modifiers](docs/modifiers.jpg)

![The setup in the pause screen's Rules panel](docs/rules-panel.jpg)

## Usage

1. Click **Boss Creator** on the main menu (below the event buttons on the right).
2. Choose a boss, Elite or not, and set the boss options in the **Boss** section.
3. Set the map, difficulty, rules, towers and sliders like in any custom challenge.
4. Press **Play**. Pressing back saves the setup and returns to the main menu. After a game you return to the
   Boss Creator with the same setup. **Reset** also resets the boss options, back to a new setup with Bloonarius, and
   **Random** also randomizes them, always into a setup that can be played: speed and health close to normal are far
   more likely than extreme ones (up to 400 %), the number of tiers is most often around 5, and in **Advanced** every
   tier gets a random boss of its own (now and then a Random tier, more often Elite in later tiers) while **Standard**
   stays one boss. A random setup that stands out gets a name that describes it, like "The Unkillable Snail" for a
   slow boss with lots of health or "No Skulls Allowed" without skulls (these names are English only for now). A name
   you typed yourself is never replaced.

![Main menu](docs/main-menu.jpg)

## Advanced Mode

Pick the **Advanced** tab at the top of the Boss section, next to **Standard**, to mix bosses in one game (#28). The
Boss Type is hidden and every tier starts with the boss it had; the cards in the **Tier Preview** right below become
buttons, each with a small pencil. Click one to pick that tier's boss from every boss, **Elite** or not, or **Random** for a surprise that is
picked when the game starts (and stays the same through restarts, retries and Continue). In the game a Random
tier stays a die in the boss line-up and the boss panel until its boss arrives. After such a game, the Boss Creator
has a **Last Game's Bosses** row: **Play Again** plays the setup once more with the same bosses Random picked, and
**Copy** makes a code with them, so friends get the same line-up, still shown as Random until each boss arrives. The
victory and defeat screens have that code too (**Copy Code With These Bosses**). With the keyboard, the
arrows step a card's boss, Enter opens the picker and Delete puts the tier back to the boss it started with.
Going back to **Standard** brings the Boss Type back and keeps your choices, so **Advanced** brings them back too.

In **Advanced**, **Boss Speed**, **Boss Health** and the **Skulls** are set per tier instead: their rows and the
Skull Preview are hidden, and each tier's picker has its own, from 10 to 2500 % speed and 10 to 2000 % health, and
Vanilla, Evenly Spaced or Custom skulls with a Skull Preview of that tier. Every tier starts with what Standard had,
and **Standard** brings that back. Speed per Tier and Health per Tier still go on top, and the cards show the result.

Each boss has its own number of skulls, and Elite often more: Bloonarius has 3 and Elite Bloonarius 7. A tier with
**Vanilla** skulls keeps its boss's, so each card shows how many skulls its tier has. A Random tier with Vanilla
skulls shows **?** until the game starts.

![Advanced Mode in the Tier Preview](docs/tier-bosses.jpg)

![Picking a tier's boss](docs/tier-boss-picker.jpg)

In the game, each tier spawns its own boss with all its abilities, and the boss panel shows that boss's portrait,
its health bar extras (Lych's regrow, Blastapopoulos' heat, Diamondback's tail, the armour bars) and, between
bosses, the one coming next. A banner names every boss as it arrives, and the **Bosses** line-up on the left shows
the whole order: defeated tiers greyed out with a tick, the boss alive framed in yellow. Click **Bosses** to fold it
away; it stays folded in later games. The boss music follows every boss that arrives. The map's boss effects (the
ambient effects and the ones along the track) stay those of a boss until it is beaten, and show the next boss's from
the round after, so a boss beaten on round 72 brings the next one's effects when round 73 starts. A Random tier's boss
keeps its secret: its effects wait until it arrives. Tiers above 5 are made from tier 5 of their own boss. Try the **Boss
Gauntlet** example: all seven bosses, one after the other.

With **Boss Event Rounds** ticked, every tier arrives on the round the official events made for its own boss, for
example Lych's round 60 when Lych is tier 2. All the other rounds follow the first tier's boss, so with Vortex or
Dreadbloon on tier 1 their extra rounds come along.

![A boss arriving](docs/boss-arrival.jpg)

![The line-up of bosses](docs/boss-lineup.jpg)

![An Advanced Mode line-up in the Rules panel, two Random tiers still a secret](docs/rules-panel-advanced.jpg)

## Saved setups

The **Saved Setups** row keeps your favourite setups in the game, so you can switch between them without share codes:

- **Save** stores the whole setup, boss options and every Challenge Editor rule, under the challenge's name. Saving
  a name you already have asks before replacing it.
- Pick a setup in the list and press **Load** to play it again. Like Paste, it shows the setup and asks before it
  replaces your current one.
- **Delete** removes the picked setup, after asking.
- After your own setups, the list has a few **examples** to try, marked in gold with "Example:", such as Marathon
  Lych and Glass Cannon, or CHIMPS Throwback for CHIMPS with the earlier CHIMPS boss events' rounds. Load one, change it and save it as your own; the examples themselves can't be deleted. The
  [website](https://pedersebastian.github.io/CustomBossChallenge/) has the same ones as share codes.

Up to 50 setups are kept, in `BloonsTD6/UserData/CustomBossChallenge/SavedSetups.json`.

The **Recently Played** row under it keeps the last 10 setups you pressed Play on, without saving them. **Load** puts
the picked one back in the editor after asking (Undo brings your setup back), and **Save** copies it into your Saved
Setups. Playing the same setup again moves it to the top. They are kept in
`BloonsTD6/UserData/CustomBossChallenge/RecentSetups.json`.

![Saved Setups](docs/saved-setups.jpg)

## Past events

The **Past Events** row opens every official Boss Bloon Event since July 2021 in a window of its own, newest first.
Search by name, map or mode, or pick a boss, a year or a mode, and press **Normal** or **Elite** to open the event
with its own rules: the map, mode and difficulty, starting cash and lives, the towers it allowed and their blocked
upgrades, the paragon limit, the bloon and boss modifiers and the boss's event rounds (also the CHIMPS events' rounds).
The setup keeps the event's name and date, and like Load it asks first and is one step for Undo.

- Rules the Boss Creator can't play, like an event round set the game doesn't have, are listed when you open the
  event and left out instead of half applied. An event whose map isn't in your version of the game says so.
- The Boss Creator times every game like a Game Time event. Events ranked on Least Cash or Least Tiers say so; turn
  on **Show Ranked Stats** in the mod's settings to see the cash and tiers you used.
- The events come from the mod's own archive (`data/boss-events/`, see its
  [README](data/boss-events/README.md) for the sources and their licences).
- The [website](https://pedersebastian.github.io/CustomBossChallenge/past-events.html) has the same list: open an
  event in the Studio, or copy its code and press **Paste** in the Boss Creator.

**What is downloaded:** every release carries the events up to its build, so the list works offline. When the game
starts, the mod also downloads the newest list from
<https://pedersebastian.github.io/CustomBossChallenge/boss-events.json> in the background (under 100 KB, or
nothing when it hasn't changed), so new events show up without an update of the mod. No personal data is sent, and
the menus never wait for it. The list is kept in `BloonsTD6/UserData/CustomBossChallenge/boss-events.json`; offline,
the mod uses that copy or its own, and asks again when you open the list. To never download it, turn off **Download
New Boss Events** under Past Events in the mod's settings (Mod Helper's Mod Settings).

## Sharing setups

The **Share Code** row at the bottom of the Boss section turns the whole setup, boss options and every Challenge Editor
rule, into a short text code:

- **Copy** puts the code on the clipboard. Paste it into Discord, Reddit or a message.
  **Copy link** in the popup gives a link that opens the setup on the website instead.
- **Paste** reads a code (or a link to one) from the clipboard, shows the challenge name, boss, tiers, map and
  difficulty, and asks before it replaces your current setup.

To look at a code without the game, paste it on the [website](https://pedersebastian.github.io/CustomBossChallenge/).
It shows the Tier Preview, skulls and rules like the Boss Creator does.

A code is only data: it can't run anything, and custom games are always unranked and never touch your records.
Codes are checked before they load: values outside what the game can play are brought back into range, settings a
player can't make in the Challenge Editor or the Boss Creator are ignored, and a code with a value of the wrong type
(or `NaN` or `Infinity`) doesn't load at all.

Codes start with `CBC` and only contain what differs from the defaults, so they are usually a few hundred
characters. If a code uses something your version of the mod doesn't have yet, the mod asks you to update instead of
loading it without those settings. A new, unchanged setup gives a code like this one:

```
CBC4:q1bKV7KqVnLKLy52LUvNKwnKL81LKVayKikqTa3VUUoGSRanpqYoWRmampkYWZgZW9bWAgA
```

And this is the Boss Gauntlet example, a different boss on each of its 7 tiers:

```
CBC3:HY2xCsMwDER_pWjWUDK04DEESiFDh5BdSQQ2dSxjOdA05N9rd7u7B_cOEDAHDI6TgrnjP7WiyqVC60UCJbcp9vtscZSU-YNdYlqmyvBlaf8ytp40U5QomxfFztEqYZlofsOJMFfFSrE8PsNguReJgBBo5SoptsuDtpA95zIr8wKmuTa38_wB
```

![Share Code](docs/share-code.jpg)

## Boss options

| Option | Range | Default | Notes |
|---|---|---|---|
| Boss Type | 7 bosses | Bloonarius | Elite toggle next to it. |
| Standard / Advanced | tabs | Standard | Hides the Boss Type, Boss Speed, Boss Health and the skulls; each tier's boss, speed, health and skulls are picked on its card in the Tier Preview: any boss, Elite or not, or Random. |
| Boss Speed | 10–2500 % | 100 % | In Advanced, set per tier in its picker. |
| Boss Health | 5–5000 % | 100 % | Steps of 5 % up to 500 %, then 10 %. In Advanced, set per tier in its picker. |
| Max Paragons | 0 – Unlimited | Unlimited | How many paragons can be placed. 0 allows none; all the way to the right has no limit. |
| Boss Tiers | 1–10 | 5 | The game is won when the last tier is defeated. |
| Speed per Tier | −10 to +50 % | 0 % | This share of a tier's normal speed is added for every tier after the first: +20 % makes tier 3 ×1.4. Capped at ×5. |
| Health per Tier | −10 to +200 % | 0 % | This share of a tier's normal health is added for every tier after the first: +100 % makes tier 5 ×5. Each tier above 5 already has ×1.5 the health of the tier before. |
| First Boss Round | 1–200 | 40 | Fills in Spawn Rounds together with Rounds Between Tiers. |
| Rounds Between Tiers | 1–50 | 20 | Fills in Spawn Rounds; 1 sends a new tier every round. |
| Spawn Rounds | comma separated rounds | 40, 60, 80, … | Missing rounds continue every 20 rounds; rounds always ascend. |
| Boss Event Rounds | on / off | on | The official boss events' rounds for the boss, moved with the tiers when Spawn Rounds differ from 40, 60, 80, 100, 120. In Advanced Mode each tier's round comes from its own boss. In CHIMPS a dropdown: off, the newest CHIMPS boss event's rounds (default; no regrow, dense) or the earlier ones' (regrow, DDTs), for every boss, or the boss's own event rounds. Hidden in Apopalypse, which plays its own random rounds. |
| Skulls | Vanilla / Evenly Spaced / Custom % | Vanilla | In Advanced, set per tier in its picker, with the count and the list below. |
| Skull Count | 0–10 | 3 | Evenly Spaced only; 0 removes all skulls. |
| Skulls at Boss HP % | comma separated % (1–99) | 75, 50, 25 | Custom only, e.g. `80, 60, 40, 20`. Use a point for decimals (`33.5`). The field shows the list as it is used: sorted, duplicates merged, invalid values dropped. |

![Tier Preview](docs/tier-preview.jpg)

Health is capped per tier like the game's own boss health limit, so very strong Elite tiers can end up with the same
health; the Tier Preview shows the capped values.

Under the cards, orange lines warn about a setup that is allowed but probably not what you meant: a start round only a
few rounds before the first boss, tiers only a few rounds apart, tiers held to the health limit, tiers that end up the same because of the game's
limits, and rules that together make a very hard challenge. They never stop Play.

The game always ends 20 rounds after the last tier arrives (round 140 for the default 5 tiers, like the weekly
events), whatever end round the editor has, and a starting round after the last tier is reset. Otherwise the
difficulty's normal last round (e.g. 60 on medium) would end the game before the later tiers arrive.

Every game mode of the Challenge Editor can be played as a boss game (Deflation and Apopalypse since #354).
Deflation keeps the challenge's start round and cash and pays nothing at all, not even for bosses. Apopalypse plays its
own random rounds without breaks, and each tier comes with its round's wave; Boss Event Rounds are left out there,
since they would replace those rounds.

### Tiers above 5

The game only has tiers 1-5, so tiers 6-10 are made from tier 5. To tell them apart, every boss has a colour theme
of its own (Elite shares it with the normal boss), and the effect gets stronger with each tier: a glowing rim and a
light sweeping over the body, the outline in the tier's colour, a pulsing aura behind the boss and a slightly bigger
model (+3 % per tier; towers still hit the same area). Vortex's lightning takes the colour too. In the boss panel, the
first stars take the tier's colour (tier 7: two coloured stars and three white ones) and the tier's number stands
next to them. Tiers 1-5 and games outside the Boss Creator keep the game's look.

![Tiers 5 to 10 of every boss](docs/tier-look.jpg)

## Safety guarantees

- Only games started from the Boss Creator are changed. Normal Boss Challenges, the weekly **Boss Event**, co-op and
  every other mode are left untouched.
- Custom games are **always unranked**, are **never saved by the game** (your Boss Challenge save is never
  overwritten; the mod keeps them in its own file to continue them) and never
  update Boss Challenge records, boss tier progress, badges or achievements. XP and Monkey Money are still earned.
- Your own Challenge Editor draft is never replaced by the boss setup.
- The only thing the mod downloads is the list of past boss events from its own website (see
  [Past events](#past-events)); it can be turned off, and no personal data is sent.
- If a BTD6 update renames or removes a game method these guards hook into, the Boss Creator stays closed and says
  which ones, instead of starting games without them. It can't notice an update that keeps a method but changes what
  it does, so after a big BTD6 update it's safest to wait for a mod update.

## Upgrading from 1.x

Version 2 replaces the Mod Settings and the "Customize" button on the Boss Challenge screen with the Boss Creator.
Old settings are not carried over, and `BloonsTD6/Btd6ModHelper/Mod Settings/CustomBossChallenge.json` can be deleted.
The Boss Creator setup is stored in `BloonsTD6/UserData/CustomBossChallenge/LastSetup.json`.

## Known limitations

- **Co-op is turned off on purpose.** Custom boss games are single player only: in co-op every player runs the game
  on their own PC, so everyone would need the mod and the same setup, or the games would get out of sync. A co-op
  Boss Challenge is always a normal one, with the game's own bosses, even if you were in the Boss Creator before.
  This is not a bug.
- Tiers above 5 use tier 5's model and abilities; only their look and their health differ (see
  [Tiers above 5](#tiers-above-5)). The glow uses a shader built for the game's Unity version; if a BTD6 update moves
  to a Unity version it doesn't work with, the glow falls back to a simpler one made from the game's own shaders until
  the mod is updated.

## Installation

### Mod Helper / Mod Browser (recommended)

1. Install [MelonLoader](https://melonwiki.xyz/) and [BTD6 Mod Helper](https://github.com/gurrenm3/BTD-Mod-Helper#readme).
2. Launch the game, open the **Mod Browser** from the Mod Helper menu, search for **Custom Boss Challenge** and
   download it.
3. Restart the game.

### Manual

1. Install MelonLoader and BTD6 Mod Helper.
2. Download `CustomBossChallenge.dll` from the
   [releases page](https://github.com/pedersebastian/CustomBossChallenge/releases).
3. Put the file in the `Mods` folder of your BTD6 installation and start the game.

## Reporting a bug

Open a [bug report](https://github.com/pedersebastian/CustomBossChallenge/issues/new?template=bug_report.yml). It
asks for:

- what you did, what you expected and what happened instead
- the mod version (shown in Mod Helper's mod list) and the game version
- the **Share Code** of your setup, if the bug happens in a boss game, so the setup can be loaded exactly
- the log file `MelonLoader/Latest.log` from your BTD6 folder, from a session where the bug happened. Older logs
  are kept in `MelonLoader/Logs`. Lines from this mod start with `[CustomBossChallenge]`; they say when a game
  is made unranked, when a share code is copied or loaded, and which values from a code or setup file were brought
  into range. Have a quick look before posting it: logs can contain folder paths from your PC.

## Building and testing

How to build the mod from source and run its automated tests is described in
[CONTRIBUTING.md](https://github.com/pedersebastian/CustomBossChallenge/blob/master/CONTRIBUTING.md) (the
**Contributing** tab on GitHub). What to do when BTD6 gets a new version is in
[Updating for a new BTD6 version](https://github.com/pedersebastian/CustomBossChallenge/blob/master/CONTRIBUTING.md#updating-for-a-new-btd6-version);
a check every three hours opens an issue for it the day the update comes out.

## For mod authors

Another mod can add its own boss to the Boss Creator:
[making a boss mod](https://github.com/pedersebastian/CustomBossChallenge/blob/master/docs/boss-mods.md). Mods with the
GitHub topic `cbc-mod` are on the website's [list of boss mods](https://pedersebastian.github.io/CustomBossChallenge/boss-mods.html).

## AI disclaimer

This mod was made with the help of AI. Most of the code, tests, documentation and translations were written by
Claude (Anthropic) through Claude Code, guided, reviewed and play-tested by me. The translations are machine-made and
may sound unnatural in some languages; corrections are welcome as a
[translation fix](https://github.com/pedersebastian/CustomBossChallenge/issues/new?template=translation.yml) or a
pull request (see [Translations](https://github.com/pedersebastian/CustomBossChallenge/blob/master/CONTRIBUTING.md#translations)).

## License

[MIT](LICENSE)

The archive of past boss events in `data/boss-events/` is Ninja Kiwi's data, from
[Ninja Kiwi's Open Data](https://data.ninjakiwi.com/), [jxu/btd6-events](https://github.com/jxu/btd6-events) and
[Blooncyclopedia](https://www.bloonswiki.com/) and the [Bloons wiki on Fandom](https://bloons.fandom.com/). The files
that use Blooncyclopedia's content are under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/),
and those that use the Fandom wiki's under [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/). The mod
carries a copy of all of them (`boss-events.json`) and downloads newer ones, each under its own licence; see
[its README](https://github.com/pedersebastian/CustomBossChallenge/blob/master/data/boss-events/README.md).

[![Requires BTD6 Mod Helper](https://raw.githubusercontent.com/gurrenm3/BTD-Mod-Helper/master/banner.png)](https://github.com/gurrenm3/BTD-Mod-Helper#readme)
