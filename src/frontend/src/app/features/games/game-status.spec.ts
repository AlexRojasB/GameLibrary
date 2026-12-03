import { GAME_STATUSES, gameStatusLabel } from './game-status';

describe('gameStatusLabel', () => {
  it('shows readable text for every status', () => {
    expect(gameStatusLabel('WantToPlay')).toBe('Want to play');
    expect(gameStatusLabel('Backlog')).toBe('Backlog');
    for (const status of GAME_STATUSES) expect(gameStatusLabel(status)).not.toMatch(/[a-z][A-Z]/);
  });

  it('returns an empty string without a status', () => {
    expect(gameStatusLabel(null)).toBe('');
  });
});
