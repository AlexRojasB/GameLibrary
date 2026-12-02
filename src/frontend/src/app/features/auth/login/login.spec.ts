import { Component } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Login } from './login';
import { SUPABASE_CLIENT } from '../../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../../core/auth/testing/supabase-client.mock';

@Component({ template: '' })
class DummyComponent {}

describe('Login', () => {
  let fixture: ComponentFixture<Login>;

  function configure(signInResponse: unknown): Router {
    const mock = createMockSupabase();
    mock.auth.signInWithPassword.mockResolvedValue(signInResponse);
    TestBed.configureTestingModule({
      imports: [Login, DummyComponent],
      providers: [
        provideRouter([
          { path: 'login', component: Login },
          { path: '', component: DummyComponent },
        ]),
        { provide: SUPABASE_CLIENT, useValue: mock.client },
      ],
    });
    fixture = TestBed.createComponent(Login);
    fixture.detectChanges();
    return TestBed.inject(Router);
  }

  async function submit(email: string, password: string): Promise<void> {
    const emailInput = fixture.nativeElement.querySelector('#login-email') as HTMLInputElement;
    emailInput.value = email;
    emailInput.dispatchEvent(new Event('input'));
    const passwordInput = fixture.nativeElement.querySelector('#login-password') as HTMLInputElement;
    passwordInput.value = password;
    passwordInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    const button = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
    button.click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('signs in and navigates home on success', async () => {
    const router = configure({
      data: { session: createTestSession(), user: createTestSession().user },
      error: null,
    });
    await router.navigateByUrl('/login');

    await submit('user@example.com', 'password');

    expect(router.url).toBe('/');
    expect(router.lastSuccessfulNavigation()?.extras.replaceUrl).toBe(true);
  });

  it('shows a normalized error and stays on the form on failure', async () => {
    const router = configure({
      data: { session: null },
      error: { name: 'AuthApiError', message: 'Invalid login credentials', status: 400 },
    });
    await router.navigateByUrl('/login');

    await submit('user@example.com', 'wrong');

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Invalid email or password.');
    expect(router.url).toBe('/login');
  });

  describe('GL-06 remember options', () => {
    beforeEach(() => { localStorage.clear(); sessionStorage.clear(); });
    afterEach(() => { localStorage.clear(); sessionStorage.clear(); });

    const ok = { data: { session: createTestSession(), user: createTestSession().user }, error: null };
    const check = (selector: string) => fixture.nativeElement.querySelector(`input[formcontrolname="${selector}"]`) as HTMLInputElement;
    const toggle = (selector: string) => { check(selector).click(); fixture.detectChanges(); };

    it('offers Keep me signed in (checked) and Remember my account (unchecked) as separate choices', () => {
      configure(ok);
      expect(check('rememberSession').checked).toBe(true);
      expect(check('rememberEmail').checked).toBe(false);
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('Keep me signed in');
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('Remember my account');
    });

    it('signs in for this tab only and remembers the email when chosen', async () => {
      const router = configure(ok);
      await router.navigateByUrl('/login');
      toggle('rememberSession');
      toggle('rememberEmail');

      await submit('user@example.com', 'password');

      expect(router.url).toBe('/');
      expect(localStorage.getItem('game-library-remember-session')).toBe('false');
      expect(localStorage.getItem('game-library-remembered-email')).toBe('user@example.com');
    });

    it('prefills a remembered email and forgets it as soon as the user opts out', () => {
      localStorage.setItem('game-library-remembered-email', 'saved@example.com');
      configure(ok);
      expect((fixture.nativeElement.querySelector('#login-email') as HTMLInputElement).value).toBe('saved@example.com');
      expect(check('rememberEmail').checked).toBe(true);

      toggle('rememberEmail');

      expect(localStorage.getItem('game-library-remembered-email')).toBeNull();
    });

    it('does not remember the email after a failed sign-in', async () => {
      const router = configure({ data: { session: null }, error: { name: 'AuthApiError', message: 'Invalid login credentials', status: 400 } });
      await router.navigateByUrl('/login');
      toggle('rememberEmail');

      await submit('user@example.com', 'wrong');

      expect(localStorage.getItem('game-library-remembered-email')).toBeNull();
    });
  });
});
