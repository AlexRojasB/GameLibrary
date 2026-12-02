import { computed, DestroyRef, inject, Injectable, signal, Signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpInterceptorFn } from '@angular/common/http';
import { AbstractControl } from '@angular/forms';
import { NavigationEnd, Router } from '@angular/router';
import { filter, finalize } from 'rxjs';

const RECOVERY_PATHS = ['/forgot-password', '/reset-password'];
const READ_METHODS = ['GET', 'HEAD', 'OPTIONS'];

/** Counts in-flight save/log/upload requests. Kept separate so the interceptor has no feature dependencies. */
@Injectable({ providedIn: 'root' })
export class UpdateWritesInFlight {
  private readonly count = signal(0);
  readonly active = computed(() => this.count() > 0);

  start(): () => void {
    this.count.update(value => value + 1);
    let released = false;
    return () => {
      if (released) return;
      released = true;
      this.count.update(value => value - 1);
    };
  }
}

export const updateWritesInterceptor: HttpInterceptorFn = (request, next) => {
  if (READ_METHODS.includes(request.method.toUpperCase())) return next(request);
  const release = inject(UpdateWritesInFlight).start();
  return next(request).pipe(finalize(release));
};

/**
 * Spec 026 safe-point gate: Update is enabled only when a full reload cannot lose
 * work or replay sensitive state. Features opt in with trackForm()/hold().
 */
@Injectable({ providedIn: 'root' })
export class UpdateSafety {
  private readonly router = inject(Router);
  private readonly writes = inject(UpdateWritesInFlight);
  private readonly url = signal(this.router.url);
  private readonly holds = signal<ReadonlySet<Signal<boolean>>>(new Set());

  constructor() {
    this.router.events
      .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(event => this.url.set(event.urlAfterRedirects));
  }

  /** The current in-app path, without query or fragment (never a callback URL). */
  readonly path = computed(() => this.url().split(/[?#]/)[0] || '/');

  readonly safe = computed(() => {
    const path = this.path();
    if (RECOVERY_PATHS.includes(path)) return false;
    if (path === '/manage/steam' && /[?&]steamLink=/.test(this.url())) return false;
    if (this.writes.active()) return false;
    for (const unsafe of this.holds()) if (unsafe()) return false;
    return true;
  });

  /** Marks the app unsafe to reload while `unsafe()` is true, until the caller is destroyed. */
  hold(unsafe: Signal<boolean>, destroyRef: DestroyRef = inject(DestroyRef)): void {
    this.holds.update(holds => new Set(holds).add(unsafe));
    destroyRef.onDestroy(() => this.holds.update(holds => {
      const next = new Set(holds);
      next.delete(unsafe);
      return next;
    }));
  }

  /** Holds while the form has unsaved (dirty) changes. Call from an injection context. */
  trackForm(form: AbstractControl, destroyRef: DestroyRef = inject(DestroyRef)): void {
    const dirty = signal(form.dirty);
    form.events.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => dirty.set(form.dirty));
    this.hold(dirty, destroyRef);
  }
}
