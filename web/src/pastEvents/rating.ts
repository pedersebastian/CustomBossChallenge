// The difficulty of a past event's normal or Elite level (#263), as the Studio and the Boss Creator rate the setup
// Past Events opens it as. Used by Past events (its stars and Hardest first) and by the Stats page (#265).

import { pastEventSetup, readSetup, type PastEvent } from "@cbc/share-code";
import { difficultyOf } from "../preview/difficulty";

export interface Rated {
  event: PastEvent;
  elite: boolean;
  points: number;
  stars: number;
}

type Made = ReturnType<typeof pastEventSetup>;

/** Each event's two setups, made once: the stars and the buttons of a level both need it, and it is slow to make */
const made = new WeakMap<PastEvent, { normal?: Made; elite?: Made }>();

/**
 * pastEventSetup, made once per event and level. Nothing changes what it gives: readSetup and encode only read it.
 */
export function setupOf(event: PastEvent, elite: boolean): Made {
  let both = made.get(event);
  if (!both) {
    both = {};
    made.set(event, both);
  }
  const key = elite ? "elite" : "normal";
  return (both[key] ??= pastEventSetup(event, elite));
}

/**
 * The difficulty of the normal or the Elite event, from the setup Past Events opens it as, or null when it can't be
 * opened (a map the game doesn't have, a boss this version doesn't know). readSetup gives the setup its code would
 * read back as without making the code, so a browser without CompressionStream rates it too.
 */
export function rate(event: PastEvent, elite: boolean): Rated | null {
  const { setup, json } = setupOf(event, elite);
  if (json === null) return null;
  const { options, challenge } = readSetup(setup.options, json);
  return { event, elite, ...difficultyOf(options, challenge) };
}
