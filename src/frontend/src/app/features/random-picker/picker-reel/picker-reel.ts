import { afterNextRender, Component, ElementRef, inject, Injector, input, OnDestroy, output, signal } from '@angular/core';

import { CoverImage } from '../../games/cover-image/cover-image';
import type { CoverReference } from '../../games/covers/cover-types';

export interface ReelCover extends CoverReference {
  key: string;
  name: string;
}

const STEP_PX = 124; // 7rem cover + 0.75rem gap
const COVER_PX = 112;
const LAND_MS = 1300;

/**
 * GL-36: decorative cover roulette shown after Pick/Skip. The server already chose `result`;
 * the strip only spins past other covers and stops on it. Hidden from assistive technology.
 *
 * Semi-roulette (owner request, 3 Dec 2026): the games already shown this round (`trail`,
 * oldest first) sit to the left, with the latest one starting inside the frame. New candidates
 * come in from the right, and the strip glides until the new game is in the frame.
 */
@Component({
  selector: 'app-picker-reel',
  imports: [CoverImage],
  template: `
    <div class="picker-reel" aria-hidden="true">
      <div class="picker-reel__strip" [style.transform]="'translateX(' + offset() + 'px)'"
        [class.is-landing]="landing()" (transitionend)="finish()">
        @for (cover of strip(); track cover.key + '-' + $index) {
          <app-cover-image class="picker-reel__cover" imageClass="picker-reel__cover"
            [class.is-shown]="$index < trailCount()" [class.is-result]="$index === strip().length - 1"
            [coverImageUrl]="cover.coverImageUrl" [coverUploadId]="cover.coverUploadId" [name]="cover.name" alt="" />
        }
      </div>
      <div class="picker-reel__frame"></div>
    </div>
  `,
  styleUrl: './picker-reel.scss',
})
export class PickerReel implements OnDestroy {
  readonly pool = input.required<ReelCover[]>();
  readonly result = input.required<ReelCover>();
  /** Games already shown this round, oldest first; the last one starts in the frame. */
  readonly trail = input<ReelCover[]>([]);
  readonly landed = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private timer: ReturnType<typeof setTimeout> | null = null;
  private done = false;

  protected readonly strip = signal<ReelCover[]>([]);
  protected readonly offset = signal(0);
  protected readonly landing = signal(false);
  protected readonly trailCount = signal(0);

  constructor() {
    afterNextRender(() => this.start(), { injector: this.injector });
  }

  private start(): void {
    const trail = this.trail().filter((cover) => cover.key !== this.result().key).slice(-4);
    const shownKeys = new Set(trail.map((cover) => cover.key));
    const others = shuffle(this.pool().filter((cover) => cover.key !== this.result().key && !shownKeys.has(cover.key)));
    const filler: ReelCover[] = [];
    for (let i = 0; others.length > 0 && filler.length < 8; i++) filler.push(others[i % others.length]);
    const strip = [...trail, ...filler, this.result()];
    this.strip.set(strip);
    this.trailCount.set(trail.length);
    const width = this.host.nativeElement.getBoundingClientRect().width;
    const centre = width / 2 - COVER_PX / 2;
    // Start with the latest shown game in the frame (or the first candidate), then glide to the result.
    const startIndex = Math.max(trail.length - 1, 0);
    this.offset.set(centre - startIndex * STEP_PX);
    requestAnimationFrame(() => requestAnimationFrame(() => {
      this.landing.set(true);
      this.offset.set(centre - (strip.length - 1) * STEP_PX);
    }));
    // transitionend can be skipped (background tab); never leave the reel up.
    this.timer = setTimeout(() => this.finish(), LAND_MS + 400);
  }

  protected finish(): void {
    if (this.done) return;
    this.done = true;
    if (this.timer) clearTimeout(this.timer);
    this.host.nativeElement.classList.add('is-landed');
    setTimeout(() => this.landed.emit(), 220);
  }

  ngOnDestroy(): void {
    if (this.timer) clearTimeout(this.timer);
    this.done = true;
  }
}

function shuffle<T>(items: T[]): T[] {
  const copy = [...items];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

/** Roulette only where motion is welcome; tests and reduced-motion users get the result directly. */
export function reelMotionAllowed(): boolean {
  return typeof window !== 'undefined'
    && typeof window.matchMedia === 'function'
    && window.matchMedia('(prefers-reduced-motion: no-preference)').matches;
}
