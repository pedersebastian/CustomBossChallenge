// How Boss Event Rounds read on the website (#80, #139): on or off, and in CHIMPS which CHIMPS events' rounds

import { CHIMPS_MODE, chimpsEventRoundSet, hasRandomRounds, usesBossEventRounds, type BossOptions } from "@cbc/share-code";
import { MOD_TEXTS } from "../modTexts";

/**
 * "No", "Yes", in CHIMPS "Newest CHIMPS events", "Earlier CHIMPS events" or "Boss's own event rounds", and in
 * Apopalypse, which plays its own random rounds (#354), "No (random rounds)" when the option is on
 */
export function eventRoundsText(options: BossOptions, mode: string): string {
  if (options.BossEventRounds && hasRandomRounds(mode)) return "No (random rounds)";
  if (!usesBossEventRounds(options, mode)) return "No";
  const chimps = chimpsEventRoundSet(options, mode);
  if (chimps === null) return mode === CHIMPS_MODE ? "Boss's own event rounds" : "Yes";
  return chimps === "chimpsbloonarius" ? "Earlier CHIMPS events" : "Newest CHIMPS events";
}

/**
 * The Boss Creator's warning for Boss Event Rounds in CHIMPS (SetupWarning.ChimpsEventRounds), naming what the picked
 * round set tests (#157), or null; the boss's own event rounds get none
 */
export function chimpsEventWarning(options: BossOptions, mode: string): string | null {
  const chimps = usesBossEventRounds(options, mode) ? chimpsEventRoundSet(options, mode) : null;
  if (chimps === null) return null;
  return chimps === "chimpsbloonarius" ? MOD_TEXTS.ChimpsEventRoundsEarlier : MOD_TEXTS.ChimpsEventRoundsNewest;
}
