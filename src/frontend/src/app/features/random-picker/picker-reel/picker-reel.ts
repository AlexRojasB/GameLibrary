import { Component, effect, ElementRef, input, OnDestroy, output, signal, untracked, viewChild } from '@angular/core';

import { CoverImage } from '../../games/cover-image/cover-image';
import type { CoverReference } from '../../games/covers/cover-types';

export interface ReelCover extends CoverReference {
  key: string;
  name: string;
}

export interface ReelSpin {
  /** Covers that can flash through the spinning slot. */
  pool: ReelCover[];
  /** The game the server already chose; the slot always stops on it. */
  result: ReelCover;
}

const STEP_PX = 80; // 4.5rem cover + 0.5rem gap
const SPIN_MS = 1300;
const FRAME_MOVE_MS = 350;

/**
 * Persistent round track (owner design, 3 Dec 2026, GL-43).
 *
 * The games shown in this round sit in a row, oldest on the left, and the current one is inside
 * the frame. When a new suggestion arrives, a new slot opens to the right of the current game,
 * covers flash through it slot-machine style until it stops on the server's choice, and then the
 * frame moves onto it. The previous games stay visible on the left. Decorative only: the server
 * chooses, and the track is hidden from assistive technology (the card below announces the game).
 */
@Component({
  selector: 'app-picker-reel',
  imports: [CoverImage],
  template: `
    <div class="picker-track" #scroller aria-hidden="true">
      <div class="picker-track__row">
        @for (cover of items(); track cover.key + '-' + $index) {
          <app-cover-image class="picker-track__cover" imageClass="picker-track__cover"
            [class.is-past]="$index !== frameIndex()"
            [coverImageUrl]="cover.coverImageUrl" [coverUploadId]="cover.coverUploadId" [name]="cover.name" alt="" />
        }
        @if (slot(); as cover) {
          <app-cover-image class="picker-track__cover picker-track__slot" imageClass="picker-track__cover"
            [class.is-landed]="slotLanded()"
            [coverImageUrl]="cover.coverImageUrl" [coverUploadId]="cover.coverUploadId" [name]="cover.name" alt="" />
        }
        @if (frameIndex() >= 0) {
          <div class="picker-track__frame" [style.transform]="'translateX(' + frameIndex() * step + 'px)'"></div>
        }
      </div>
    </div>
  `,
  styleUrl: './picker-reel.scss',
})
export class PickerReel implements OnDestroy {
  /** Games already shown this round, oldest first. Without a spin, the last one is current. */
  readonly items = input<ReelCover[]>([]);
  /** A new suggestion to reveal in a slot to the right of the current game. */
  readonly spin = input<ReelSpin | null>(null);
  readonly landed = output<void>();

  protected readonly step = STEP_PX;
  protected readonly slot = signal<ReelCover | null>(null);
  protected readonly slotLanded = signal(false);
  protected readonly frameIndex = signal(-1);

  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
  private timers: ReturnType<typeof setTimeout>[] = [];

  constructor() {
    effect(() => {
      const spin = this.spin();
      const count = this.items().length;
      untracked(() => (spin ? this.start(spin, count) : this.settle(count)));
    });
  }

  private settle(count: number): void {
    this.clearTimers();
    this.slot.set(null);
    this.slotLanded.set(false);
    this.frameIndex.set(count - 1);
    this.scrollToEnd();
  }

  private start(spin: ReelSpin, count: number): void {
    this.clearTimers();
    this.slotLanded.set(false);
    this.frameIndex.set(count - 1);
    const shown = new Set(this.items().map((cover) => cover.key));
    const candidates = shuffle(spin.pool.filter((cover) => cover.key !== spin.result.key && !shown.has(cover.key)));
    this.slot.set(candidates[0] ?? spin.result);
    this.scrollToEnd();

    // Slot machine: flips start fast and slow down, then stop on the result.
    let elapsed = 0;
    let delay = 55;
    let i = 1;
    while (candidates.length > 1 && elapsed + delay < SPIN_MS) {
      elapsed += delay;
      const cover = candidates[i % candidates.length];
      this.later(elapsed, () => this.slot.set(cover));
      delay = Math.round(delay * 1.17);
      i++;
    }
    this.later(SPIN_MS, () => {
      this.slot.set(spin.result);
      this.slotLanded.set(true);
      this.frameIndex.set(count); // the frame slides from the old current onto the new slot
    });
    this.later(SPIN_MS + FRAME_MOVE_MS + 250, () => this.landed.emit());
  }

  private later(ms: number, run: () => void): void {
    this.timers.push(setTimeout(run, ms));
  }

  private scrollToEnd(): void {
    queueMicrotask(() => requestAnimationFrame(() => {
      const element = this.scroller()?.nativeElement;
      if (element && typeof element.scrollTo === 'function') element.scrollTo({ left: element.scrollWidth, behavior: reelMotionAllowed() ? 'smooth' : 'auto' });
    }));
  }

  private clearTimers(): void {
    this.timers.forEach(clearTimeout);
    this.timers = [];
  }

  ngOnDestroy(): void {
    this.clearTimers();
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

/** Spins only where motion is welcome; tests and reduced-motion users get the result directly. */
export function reelMotionAllowed(): boolean {
  return typeof window !== 'undefined'
    && typeof window.matchMedia === 'function'
    && window.matchMedia('(prefers-reduced-motion: no-preference)').matches;
}
