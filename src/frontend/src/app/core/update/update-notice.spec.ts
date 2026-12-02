import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AppUpdate } from './app-update';
import { UpdateNotice } from './update-notice';

describe('UpdateNotice (spec 026)', () => {
  const visible = signal(false);
  const canUpdate = signal(true);
  const unrecoverable = signal(false);
  const fake = { visible, canUpdate, unrecoverable, update: vi.fn(), later: vi.fn() };

  beforeEach(() => {
    visible.set(false); canUpdate.set(true); unrecoverable.set(false);
    fake.update.mockReset(); fake.later.mockReset();
    TestBed.configureTestingModule({ imports: [UpdateNotice], providers: [{ provide: AppUpdate, useValue: fake }] });
  });

  function render(): HTMLElement {
    const fixture = TestBed.createComponent(UpdateNotice);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('renders nothing until a version is ready, then a polite status region', () => {
    expect(render().querySelector('[role="status"]')).toBeNull();
    visible.set(true);
    const region = render().querySelector('[role="status"]')!;
    expect(region.getAttribute('aria-live')).toBe('polite');
  });

  it('offers Update then Later, named and in order', () => {
    visible.set(true);
    const el = render();
    expect(el.querySelector('section')!.getAttribute('aria-labelledby')).toBe('update-notice-title');
    expect(el.textContent).toContain('A new version is available');
    const buttons = [...el.querySelectorAll('button')];
    expect(buttons.map(b => b.textContent!.trim())).toEqual(['Update', 'Later']);
    buttons[0].click();
    buttons[1].click();
    expect(fake.update).toHaveBeenCalledOnce();
    expect(fake.later).toHaveBeenCalledOnce();
  });

  it('disables Update with a hint when it is not safe to reload', () => {
    visible.set(true);
    canUpdate.set(false);
    const el = render();
    const update = el.querySelector('button')!;
    expect(update.disabled).toBe(true);
    expect(update.getAttribute('aria-describedby')).toBe('update-notice-hint');
    expect(el.querySelector('#update-notice-hint')!.textContent).toContain("Finish what you're doing to update.");
  });

  it('explains an unrecoverable state', () => {
    visible.set(true);
    unrecoverable.set(true);
    expect(render().textContent).toContain('can no longer load some files');
  });
});
