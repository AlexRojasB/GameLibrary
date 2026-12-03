import { Component, computed, input } from '@angular/core';

/**
 * GL-41: placeholder rows shown while a list loads, shaped like the cards
 * that will replace them. Screen readers get the label as a status message;
 * the shapes themselves are hidden from them. The shimmer only runs when the
 * person allows motion.
 */
@Component({
  selector: 'app-skeleton-list',
  template: `
    <p class="skeleton-list__label" role="status">{{ label() }}</p>
    <div class="skeleton-list" aria-hidden="true">
      @for (row of rows(); track row) {
        <div class="skeleton-list__row">
          @if (covers()) {
            <span class="skeleton skeleton--cover"></span>
          }
          <span class="skeleton-list__lines">
            <span class="skeleton skeleton--title"></span>
            <span class="skeleton skeleton--line"></span>
          </span>
        </div>
      }
    </div>
  `,
  styleUrl: './skeleton-list.scss',
})
export class SkeletonList {
  readonly count = input(4);
  readonly label = input('Loading…');
  readonly covers = input(true);
  protected readonly rows = computed(() => Array.from({ length: this.count() }, (_, index) => index));
}
