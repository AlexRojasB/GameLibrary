/**
 * Display text for Steam's accumulated playtime (GL-26, spec 030). Steam playtime is
 * reference data from Steam; it is separate from, and never replaces, manual play logs.
 * `null` minutes means Steam did not report playtime (unknown), which is not the same
 * as 0 (never played on Steam).
 */
export function steamPlaytimeText(minutes: number | null): string {
  if (minutes === null) return 'Steam playtime unknown';
  if (minutes <= 0) return 'Not played on Steam';
  if (minutes < 60) return `${minutes} min on Steam`;
  const hours = Math.round(minutes / 6) / 10;
  return `${Number.isInteger(hours) ? hours : hours.toFixed(1)} h on Steam`;
}

/** Text for a library game, or null when the game did not come from Steam. */
export function libraryGameSteamPlaytime(game: { steamAppId?: number | null; steamPlaytimeMinutes?: number | null }): string | null {
  if (game.steamAppId === null || game.steamAppId === undefined) return null;
  return steamPlaytimeText(game.steamPlaytimeMinutes ?? null);
}
