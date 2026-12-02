import { DOCUMENT as DOCUMENT_TOKEN } from '@angular/common';
import { ApplicationRef, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router as RouterToken } from '@angular/router';
import { SwUpdate, VersionEvent } from '@angular/service-worker';
import { BehaviorSubject, Subject } from 'rxjs';

import { APP_RELOAD, AppUpdate, UPDATE_CHECK_INTERVAL_MS } from './app-update';
import { UpdateSafety } from './update-safety';

@Component({ template: '' })
class Blank {}

class FakeSwUpdate {
  isEnabled = true;
  readonly versionUpdates = new Subject<VersionEvent>();
  readonly unrecoverable = new Subject<{ type: 'UNRECOVERABLE_STATE'; reason: string }>();
  checks = 0;
  result: () => Promise<boolean> = () => Promise.resolve(false);
  checkForUpdate(): Promise<boolean> {
    this.checks++;
    return this.result();
  }
}

const version = { hash: 'b', appData: {} };

describe('AppUpdate (spec 026)', () => {
  let sw: FakeSwUpdate;
  let stable: BehaviorSubject<boolean>;
  let replace: ReturnType<typeof vi.fn<(path: string) => void>>;
  let visibility: DocumentVisibilityState;

  function setup(enabled = true): AppUpdate {
    sw = new FakeSwUpdate();
    sw.isEnabled = enabled;
    stable = new BehaviorSubject(false);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: Blank }]),
        { provide: SwUpdate, useValue: sw },
        { provide: ApplicationRef, useValue: { isStable: stable } },
        { provide: APP_RELOAD, useValue: (path: string) => replace(path) },
      ],
    });
    replace = vi.fn<(path: string) => void>();
    const doc = TestBed.inject(DOCUMENT_TOKEN);
    Object.defineProperty(doc, 'visibilityState', { configurable: true, get: () => visibility });
    visibility = 'visible';
    const update = TestBed.inject(AppUpdate);
    update.start();
    return update;
  }

  function resume(): void {
    TestBed.inject(DOCUMENT_TOKEN).dispatchEvent(new Event('visibilitychange'));
  }

  const settle = () => new Promise<void>(resolve => setTimeout(resolve));

  afterEach(() => vi.useRealTimers());

  it('does nothing when the service worker is disabled', () => {
    setup(false);
    stable.next(true);
    resume();
    expect(sw.checks).toBe(0);
  });

  it('checks once the app is stable and when it becomes visible again, at most every 15 minutes', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    setup();
    expect(sw.checks).toBe(0);
    stable.next(true);
    expect(sw.checks).toBe(1);
    await settle();
    resume();
    expect(sw.checks).toBe(1);
    vi.setSystemTime(Date.now() + UPDATE_CHECK_INTERVAL_MS + 1);
    resume();
    expect(sw.checks).toBe(2);
    await settle();
    visibility = 'hidden';
    vi.setSystemTime(Date.now() + UPDATE_CHECK_INTERVAL_MS + 1);
    resume();
    expect(sw.checks).toBe(2);
  });

  it('deduplicates concurrent checks and stays silent on failure', async () => {
    const update = setup();
    let fail!: (error: Error) => void;
    sw.result = () => new Promise((_, reject) => { fail = reject; });
    const first = update.check(true);
    const second = update.check(true);
    expect(sw.checks).toBe(1);
    fail(new Error('offline'));
    await expect(first).resolves.toBeUndefined();
    await second;
    expect(update.visible()).toBe(false);
  });

  it('shows the notice only on VERSION_READY', () => {
    const update = setup();
    sw.versionUpdates.next({ type: 'VERSION_DETECTED', version });
    expect(update.installing()).toBe(true);
    expect(update.visible()).toBe(false);
    sw.versionUpdates.next({ type: 'VERSION_INSTALLATION_FAILED', version, error: 'x' });
    expect(update.installing()).toBe(false);
    expect(update.visible()).toBe(false);
    sw.versionUpdates.next({ type: 'VERSION_READY', currentVersion: { hash: 'a' }, latestVersion: version });
    expect(update.visible()).toBe(true);
  });

  it('Later hides the notice until the next resume', () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    const update = setup();
    sw.versionUpdates.next({ type: 'VERSION_READY', currentVersion: { hash: 'a' }, latestVersion: version });
    update.later();
    expect(update.visible()).toBe(false);
    resume();
    expect(update.visible()).toBe(true);
  });

  it('shows the notice for an unrecoverable state', () => {
    const update = setup();
    sw.unrecoverable.next({ type: 'UNRECOVERABLE_STATE', reason: 'missing chunk' });
    expect(update.visible()).toBe(true);
    expect(update.unrecoverable()).toBe(true);
  });

  it('Update reloads the current path without query parameters, only when safe', async () => {
    const update = setup();
    const safety = TestBed.inject(UpdateSafety);
    await TestBed.inject(RouterToken).navigateByUrl('/library?tab=games#top');
    sw.versionUpdates.next({ type: 'VERSION_READY', currentVersion: { hash: 'a' }, latestVersion: version });

    const dirty = signal(true);
    TestBed.runInInjectionContext(() => safety.hold(dirty));
    expect(update.canUpdate()).toBe(false);
    update.update();
    expect(replace).not.toHaveBeenCalled();

    dirty.set(false);
    expect(update.canUpdate()).toBe(true);
    update.update();
    expect(replace).toHaveBeenCalledWith('/library');
  });
});
