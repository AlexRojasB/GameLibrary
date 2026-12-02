import { ApplicationRef, computed, DestroyRef, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { SwUpdate, VersionEvent } from '@angular/service-worker';
import { filter, first } from 'rxjs';

import { UpdateSafety } from './update-safety';

export const UPDATE_CHECK_INTERVAL_MS = 15 * 60 * 1000;

/** Clean full-document navigation; replaceable in tests. */
export const APP_RELOAD = new InjectionToken<(path: string) => void>('APP_RELOAD', {
  factory: () => {
    const document = inject(DOCUMENT);
    return path => document.location.replace(path);
  },
});

/**
 * Spec 026: tells the user when a new version is downloaded and ready. It never
 * reloads on its own and never calls activateUpdate() on the live app.
 */
@Injectable({ providedIn: 'root' })
export class AppUpdate {
  private readonly updates = inject(SwUpdate, { optional: true }); // Absent in unit tests.
  private readonly document = inject(DOCUMENT);
  private readonly appRef = inject(ApplicationRef);
  private readonly safety = inject(UpdateSafety);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reload = inject(APP_RELOAD);

  private readonly ready = signal(false);
  private readonly dismissed = signal(false);
  private checking: Promise<void> | null = null;
  private lastCheck = Number.NEGATIVE_INFINITY;
  private started = false;

  readonly installing = signal(false);
  readonly unrecoverable = signal(false);
  readonly visible = computed(() => (this.ready() || this.unrecoverable()) && !this.dismissed());
  readonly canUpdate = computed(() => this.safety.safe());

  start(): void {
    const updates = this.updates;
    if (this.started || !updates?.isEnabled) return;
    this.started = true;
    const versions = updates.versionUpdates.subscribe(event => this.onVersion(event));
    const broken = updates.unrecoverable.subscribe(() => {
      this.unrecoverable.set(true);
      this.dismissed.set(false);
    });
    const stable = this.appRef.isStable.pipe(filter(Boolean), first()).subscribe(() => void this.check(true));
    const view = this.document.defaultView;
    const resume = () => {
      if (this.document.visibilityState !== 'visible') return;
      if (this.ready() || this.unrecoverable()) this.dismissed.set(false); // Later lasts until the next resume.
      void this.check(false);
    };
    this.document.addEventListener('visibilitychange', resume);
    view?.addEventListener('online', resume);
    this.destroyRef.onDestroy(() => {
      versions.unsubscribe();
      broken.unsubscribe();
      stable.unsubscribe();
      this.document.removeEventListener('visibilitychange', resume);
      view?.removeEventListener('online', resume);
    });
  }

  /** Throttled, deduplicated check. Failures stay silent and retry on the next trigger. */
  check(force: boolean): Promise<void> {
    if (!this.updates?.isEnabled) return Promise.resolve();
    if (this.checking) return this.checking;
    const now = Date.now();
    if (!force && now - this.lastCheck < UPDATE_CHECK_INTERVAL_MS) return Promise.resolve();
    this.lastCheck = now;
    this.checking = this.updates.checkForUpdate()
      .then(() => undefined, () => undefined)
      .finally(() => { this.checking = null; });
    return this.checking;
  }

  later(): void {
    this.dismissed.set(true);
  }

  update(): void {
    if (!this.visible() || !this.canUpdate()) return;
    // Clean full-document navigation to the current in-app path, never a callback/query URL.
    this.reload(this.safety.path());
  }

  private onVersion(event: VersionEvent): void {
    switch (event.type) {
      case 'VERSION_DETECTED':
        this.installing.set(true);
        break;
      case 'VERSION_READY':
        this.installing.set(false);
        this.ready.set(true);
        this.dismissed.set(false);
        break;
      case 'VERSION_INSTALLATION_FAILED':
        this.installing.set(false);
        break;
    }
  }
}
