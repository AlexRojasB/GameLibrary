import { libraryGameSteamPlaytime, steamPlaytimeText } from './steam-playtime';

describe('steamPlaytimeText', () => {
  it('distinguishes unknown from zero', () => {
    expect(steamPlaytimeText(null)).toBe('Steam playtime unknown');
    expect(steamPlaytimeText(0)).toBe('Not played on Steam');
  });

  it('shows minutes under an hour and hours to one decimal above', () => {
    expect(steamPlaytimeText(45)).toBe('45 min on Steam');
    expect(steamPlaytimeText(60)).toBe('1 h on Steam');
    expect(steamPlaytimeText(754)).toBe('12.6 h on Steam');
    expect(steamPlaytimeText(123_456)).toBe('2057.6 h on Steam');
  });
});

describe('libraryGameSteamPlaytime', () => {
  it('is null for games that did not come from Steam', () => {
    expect(libraryGameSteamPlaytime({ steamAppId: null, steamPlaytimeMinutes: null })).toBeNull();
    expect(libraryGameSteamPlaytime({})).toBeNull();
  });

  it('describes Steam games, including unknown playtime', () => {
    expect(libraryGameSteamPlaytime({ steamAppId: 570, steamPlaytimeMinutes: null })).toBe('Steam playtime unknown');
    expect(libraryGameSteamPlaytime({ steamAppId: 570, steamPlaytimeMinutes: 120 })).toBe('2 h on Steam');
  });
});
