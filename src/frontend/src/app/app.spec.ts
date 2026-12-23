import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { Component } from '@angular/core';
import { App } from './app';
import { AUTH_CLIENT } from './core/auth/auth-client';
import { createMockAuthClient } from './core/auth/testing/auth-client.mock';

@Component({ selector: 'app-route-stub', template: '' })
class RouteStub {}

describe('App', () => {
  let mock: ReturnType<typeof createMockAuthClient>;
  beforeEach(async () => {
    mock = createMockAuthClient();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([{ path: 'play-log', component: RouteStub }]), { provide: AUTH_CLIENT, useValue: mock.client }],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('keeps one stable outlet while entering public recovery routes', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([
      { path: 'forgot-password', component: RouteStub },
      { path: 'reset-password', component: RouteStub },
    ]);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const outlet = element.querySelector('router-outlet');
    for (const path of ['/forgot-password', '/reset-password']) {
      await router.navigateByUrl(path);
      await fixture.whenStable();
      fixture.detectChanges();
      expect(element.querySelector('router-outlet')).toBe(outlet);
      expect(element.querySelector('.app-auth')).toBeTruthy();
      expect(element.querySelector('.app-shell__desktop-nav')).toBeNull();
      expect(element.querySelectorAll('router-outlet')).toHaveLength(1);
    }
  });

  it('shows the Game Library logo in the header and above the auth pages, but not on /health', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([
      { path: '', component: RouteStub },
      { path: 'login', component: RouteStub },
      { path: 'health', component: RouteStub },
    ]);
    const fixture = TestBed.createComponent(App);
    const element = fixture.nativeElement as HTMLElement;
    const visit = async (path: string) => {
      await router.navigateByUrl(path);
      await fixture.whenStable();
      fixture.detectChanges();
    };

    await visit('/');
    expect(element.querySelector('.app-shell__brand img')?.getAttribute('src')).toBe('logo.svg');
    expect(element.querySelector('.app-auth__brand')).toBeNull();

    await visit('/login');
    expect(element.querySelector('.app-auth__brand img')?.getAttribute('src')).toBe('logo.svg');
    expect(element.querySelector('.app-auth__brand')?.textContent).toContain('Game Library');

    await visit('/health');
    expect(element.querySelector('.app-auth__brand')).toBeNull();
  });

  it('shows Play Log in desktop nav and as the fifth mobile tab', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    const desktopLinks = [...element.querySelectorAll('.app-shell__desktop-nav a')].map((link) => link.textContent?.trim());
    const mobileLinks = [...element.querySelectorAll('.app-shell__mobile-nav a')].map((link) => link.textContent?.trim());

    expect(desktopLinks).toEqual(['Home', 'Library', 'Pick', 'Play Log', 'Manage']);
    expect(mobileLinks).toEqual(['Home', 'Library', 'Pick', 'Play Log', 'Manage']);
  });

  it('shows a 44px account button with the email initial that opens Account (GL-35)', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    const account = element.querySelector<HTMLAnchorElement>('.app-shell__account-link');
    expect(account?.getAttribute('href')).toBe('/account');
    expect(account?.getAttribute('aria-label')).toMatch(/^Account settings for /);
    expect(element.querySelector('.app-shell__avatar')?.textContent?.trim()).toMatch(/^[A-Z]$/);
  });

  it('says so when Log out could not be confirmed, and leaves only when it is', async () => {
    const router = TestBed.inject(Router);
    router.resetConfig([{ path: '', component: RouteStub }, { path: 'login', component: RouteStub }]);
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const logout = async () => {
      element.querySelector<HTMLButtonElement>('.app-shell__account button')!.click();
      await fixture.whenStable();
      fixture.detectChanges();
    };
    mock.auth.signOut.mockRejectedValueOnce(new Error('offline'));
    await logout();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('You are still signed in.');
    expect(router.url).toBe('/');
    await logout();
    expect(router.url).toBe('/login');
    expect(element.querySelector('[role="alert"]')).toBeNull();
  });

  it('does not mark Manage active on Play Log', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/play-log');
    await fixture.whenStable();
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.app-shell__desktop-nav a[href="/play-log"]')?.classList.contains('is-active')).toBe(true);
    expect(element.querySelector('.app-shell__desktop-nav a[href="/manage"]')?.classList.contains('is-active')).toBe(false);
    expect(element.querySelector('.app-shell__mobile-nav a[href="/play-log"]')?.classList.contains('is-active')).toBe(true);
    expect(element.querySelector('.app-shell__mobile-nav a[href="/manage"]')?.classList.contains('is-active')).toBe(false);
  });
});
