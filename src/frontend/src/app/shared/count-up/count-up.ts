import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';

const COUNT_UP_MS = 650;

/** Whether the person allows decorative motion (false in tests and with reduce motion). */
export function motionAllowed(): boolean {
  return typeof window !== 'undefined'
    && typeof window.matchMedia === 'function'
    && window.matchMedia('(prefers-reduced-motion: no-preference)').matches;
}

/**
 * GL-41: a number that counts up to its value with an ease-out, once per
 * change. With reduce motion (or no animation frames) it shows the value
 * straight away. The final value is always what screen readers get.
 */
@Component({
  selector: 'app-count-up',
  template: `<span aria-hidden="true">{{ shown() }}</span><span class="visually-hidden">{{ value() }}</span>`,
  styles: `
    :host { font-variant-numeric: tabular-nums; }
    .visually-hidden {
      position: absolute; width: 1px; height: 1px; overflow: hidden;
      clip: rect(0 0 0 0); clip-path: inset(50%); white-space: nowrap;
    }
  `,
})
export class CountUp {
  readonly value = input.required<number>();
  protected readonly shown = signal(0);
  private frame: number | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stop());
    effect(() => {
      const target = this.value();
      untracked(() => this.animateTo(target));
    });
  }

  private animateTo(target: number): void {
    this.stop();
    const from = this.shown();
    if (!motionAllowed() || typeof requestAnimationFrame !== 'function' || from === target) {
      this.shown.set(target);
      return;
    }
    const started = performance.now();
    const step = (now: number) => {
      const progress = Math.min(1, (now - started) / COUNT_UP_MS);
      const eased = 1 - Math.pow(1 - progress, 3);
      this.shown.set(Math.round(from + (target - from) * eased));
      this.frame = progress < 1 ? requestAnimationFrame(step) : null;
    };
    this.frame = requestAnimationFrame(step);
  }

  private stop(): void {
    if (this.frame !== null) cancelAnimationFrame(this.frame);
    this.frame = null;
  }
}
