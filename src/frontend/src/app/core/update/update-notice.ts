import { ChangeDetectionStrategy, Component, inject } from '@angular/core';

import { AppUpdate } from './app-update';

@Component({
  selector: 'app-update-notice',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <!-- Rendered only when needed, so pages keep a single status region otherwise. -->
    @if (update.visible()) {
      <div class="update-notice" role="status" aria-live="polite">
        <section class="update-notice__card" aria-labelledby="update-notice-title">
          <p id="update-notice-title" class="update-notice__title">A new version is available</p>
          @if (update.unrecoverable()) {
            <p class="update-notice__detail">This version can no longer load some files. Update to keep using the app.</p>
          }
          @if (!update.canUpdate()) {
            <p id="update-notice-hint" class="update-notice__detail">Finish what you're doing to update.</p>
          }
          <div class="update-notice__actions">
            <button type="button" class="button button--primary" (click)="update.update()"
              [disabled]="!update.canUpdate()" [attr.aria-describedby]="update.canUpdate() ? null : 'update-notice-hint'">Update</button>
            <button type="button" class="button button--ghost" (click)="update.later()">Later</button>
          </div>
        </section>
      </div>
    }
  `,
  styles: `
    .update-notice {
      position: fixed;
      right: 0.75rem;
      bottom: calc(5.5rem + env(safe-area-inset-bottom, 0px));
      left: 0.75rem;
      z-index: 30;
      display: flex;
      justify-content: center;
      pointer-events: none;
    }
    .update-notice__card {
      width: min(100%, 26rem);
      padding: 0.9rem 1rem;
      border: 1px solid var(--color-line);
      border-radius: var(--radius-card);
      background: var(--color-surface-raised);
      box-shadow: var(--shadow-soft);
      pointer-events: auto;
    }
    .update-notice__title { margin: 0; font-weight: 800; }
    .update-notice__detail { margin: 0.35rem 0 0; color: var(--color-muted); font-size: 0.92rem; }
    .update-notice__actions { display: flex; gap: 0.5rem; margin-top: 0.75rem; }
    .update-notice__actions .button { min-height: 44px; min-width: 44px; }
    @media (min-width: 760px) {
      .update-notice { bottom: 1.25rem; justify-content: flex-end; }
    }
  `,
})
export class UpdateNotice {
  protected readonly update = inject(AppUpdate);
}
