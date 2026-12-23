import { expect, type Locator } from '@playwright/test';

const minimum = 44;

// boundingBox() subtracts 32-bit float edges, so an exact 44px control at a fractional
// page offset can read 43.99998. Rounding to 1/100px drops that noise only; a control
// that is really smaller (43.9px) still fails.
export async function expectTouchTarget(control: Locator, sides: ('width' | 'height')[] = ['width', 'height']) {
  const box = await control.boundingBox();
  expect(box).not.toBeNull();
  for (const side of sides) expect(Math.round(box![side] * 100) / 100, side).toBeGreaterThanOrEqual(minimum);
  return box!;
}
