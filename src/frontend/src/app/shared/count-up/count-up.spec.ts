import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { CountUp } from './count-up';

@Component({ imports: [CountUp], template: `<app-count-up [value]="value()" />` })
class Host {
  readonly value = signal(12);
}

describe('CountUp', () => {
  it('shows the value directly when motion is not allowed and keeps a readable copy', () => {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[aria-hidden="true"]')?.textContent).toBe('12');
    expect(root.querySelector('.visually-hidden')?.textContent).toBe('12');

    fixture.componentInstance.value.set(131);
    fixture.detectChanges();
    expect(root.querySelector('[aria-hidden="true"]')?.textContent).toBe('131');
  });
});
