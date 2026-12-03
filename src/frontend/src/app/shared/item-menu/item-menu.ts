import { Component, ElementRef, HostListener, inject, input, viewChild } from '@angular/core';

/**
 * GL-34 (#11): a small "More actions" menu for list cards. Keeps rare or
 * destructive actions (such as Delete) one tap away from the primary Edit
 * button. Built on <details> so it works without JavaScript focus traps and
 * the projected buttons stay in the DOM.
 */
@Component({
  selector: 'app-item-menu',
  template: `
    <details #menu class="item-menu">
      <summary class="item-menu__trigger" [attr.aria-label]="label()" [attr.title]="label()">
        <span aria-hidden="true">⋯</span>
      </summary>
      <div class="item-menu__panel">
        <ng-content />
      </div>
    </details>
  `,
  styleUrl: './item-menu.scss',
})
export class ItemMenu {
  readonly label = input('More actions');
  private readonly menu = viewChild.required<ElementRef<HTMLDetailsElement>>('menu');
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;

  close(): void {
    this.menu().nativeElement.open = false;
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: Event): void {
    const target = event.target as Element | null;
    // Close on any click outside, and after choosing an action inside the panel.
    if (!target || !this.host.contains(target) || target.closest('.item-menu__panel button, .item-menu__panel a')) {
      this.close();
    }
  }

  @HostListener('keydown.escape')
  protected onEscape(): void {
    const details = this.menu().nativeElement;
    if (!details.open) return;
    details.open = false;
    details.querySelector('summary')?.focus();
  }
}
