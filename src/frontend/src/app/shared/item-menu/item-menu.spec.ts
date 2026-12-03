import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { ItemMenu } from './item-menu';

@Component({
  imports: [ItemMenu],
  template: `
    <app-item-menu label="More actions for Halo">
      <button type="button" class="danger" (click)="deleted = deleted + 1">Delete</button>
    </app-item-menu>
    <p class="outside">Outside</p>
  `,
})
class Host {
  deleted = 0;
}

describe('ItemMenu', () => {
  function setup() {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      root,
      details: root.querySelector('details') as HTMLDetailsElement,
      summary: root.querySelector('summary') as HTMLElement,
      action: root.querySelector('button.danger') as HTMLButtonElement,
    };
  }

  it('labels the trigger and keeps projected actions inside a closed menu', () => {
    const { summary, details, action } = setup();
    expect(summary.getAttribute('aria-label')).toBe('More actions for Halo');
    expect(details.open).toBe(false);
    expect(details.contains(action)).toBe(true);
  });

  it('runs the action and closes the menu after choosing it', () => {
    const { fixture, details, action } = setup();
    details.open = true;
    action.click();
    expect(fixture.componentInstance.deleted).toBe(1);
    expect(details.open).toBe(false);
  });

  it('closes on an outside click and on Escape', () => {
    const { root, details } = setup();
    details.open = true;
    (root.querySelector('.outside') as HTMLElement).click();
    expect(details.open).toBe(false);
    details.open = true;
    details.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(details.open).toBe(false);
  });
});
