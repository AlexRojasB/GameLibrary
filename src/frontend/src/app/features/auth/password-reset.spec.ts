import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormGroupDirective } from '@angular/forms';
import { By } from '@angular/platform-browser';
import { provideRouter, Router } from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';
import { AUTH_CLIENT, AuthRequestError } from '../../core/auth/auth-client';
import { RECOVERY_TOKEN } from '../../core/auth/password-recovery';
import { accountOf, createMockAuthClient, createTestSession } from '../../core/auth/testing/auth-client.mock';
import { ForgotPassword } from './forgot-password/forgot-password';
import { ResetPassword } from './reset-password/reset-password';
import { Login } from './login/login';
import { Register } from './register/register';

@Component({ template: '' })
class LoginStub {}

function fill(fixture: ComponentFixture<unknown>, id: string, value: string): void {
  const input: HTMLInputElement = fixture.nativeElement.querySelector('#' + id);
  input.value = value;
  input.dispatchEvent(new Event('input'));
  fixture.detectChanges();
}

describe('password reset email request', () => {
  let fixture: ComponentFixture<ForgotPassword>;
  let mock: ReturnType<typeof createMockAuthClient>;
  beforeEach(() => {
    mock = createMockAuthClient();
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AUTH_CLIENT, useValue: mock.client }] });
    fixture = TestBed.createComponent(ForgotPassword);
    fixture.detectChanges();
  });

  it('validates email before requesting and blocks duplicate submissions', async () => {
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.requestPasswordReset).not.toHaveBeenCalled();
    let resolve!: () => void;
    mock.auth.requestPasswordReset.mockReturnValue(new Promise(done => resolve = done));
    fill(fixture, 'recovery-email', 'synthetic@example.test');
    const pending = fixture.componentInstance.onSubmit();
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.requestPasswordReset).toHaveBeenCalledExactlyOnceWith('synthetic@example.test', window.location.origin + '/reset-password');
    resolve();
    await pending;
  });

  it.each(['known@example.test', 'missing@example.test', 'provider-4xx@example.test'])('uses the same neutral confirmation for %s', async email => {
    if (email.startsWith('provider')) mock.auth.requestPasswordReset.mockRejectedValue(new AuthRequestError(400, 'private account status'));
    fill(fixture, 'recovery-email', email);
    await fixture.componentInstance.onSubmit();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('If an account exists for that email address');
    expect(fixture.nativeElement.textContent).not.toContain(email);
    expect(fixture.nativeElement.textContent).not.toContain('private account status');
  });

  it.each([429, 503, 0])('handles failure %s with a safe retry message', async status => {
    mock.auth.requestPasswordReset.mockRejectedValue(new AuthRequestError(status, 'sensitive provider details'));
    fill(fixture, 'recovery-email', 'synthetic@example.test');
    await fixture.componentInstance.onSubmit();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain(status === 429 ? 'Too many requests' : 'Unable to request');
    expect(fixture.nativeElement.textContent).not.toContain('sensitive');
    mock.auth.requestPasswordReset.mockResolvedValue(undefined);
    await fixture.componentInstance.onSubmit();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('If an account exists');
  });
});

describe('password update from an emailed link', () => {
  afterEach(() => vi.restoreAllMocks());
  let fixture: ComponentFixture<ResetPassword>;
  let mock: ReturnType<typeof createMockAuthClient>;
  let auth: AuthService;
  const session = createTestSession();

  async function setup(token: string | null = 'synthetic-token'): Promise<void> {
    mock = createMockAuthClient(session);
    TestBed.configureTestingModule({ providers: [
      provideRouter([{ path: 'login', component: LoginStub }]),
      { provide: RECOVERY_TOKEN, useValue: () => token },
      { provide: AUTH_CLIENT, useValue: mock.client },
    ] });
    auth = TestBed.inject(AuthService);
    await auth.initialize();
    fixture = TestBed.createComponent(ResetPassword);
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('preserves GL-07 toggling, validates the new password and never touches the signed-in session', async () => {
    await setup();
    const password: HTMLInputElement = fixture.nativeElement.querySelector('#reset-password');
    expect(password.type).toBe('password');
    expect(password.autocomplete).toBe('new-password');
    expect(password.labels?.[0].textContent).toBe('New password');
    fill(fixture, 'reset-password', 'short');
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.resetPassword).not.toHaveBeenCalled();
    const toggle: HTMLButtonElement = fixture.nativeElement.querySelector('button[aria-controls]');
    expect(toggle.type).toBe('button');
    expect(toggle.getAttribute('aria-label')).toBe('Show password');
    expect(toggle.getAttribute('aria-controls')).toBe(password.id);
    expect(toggle.textContent.trim()).toBe('');
    expect(toggle.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(toggle.querySelector('svg')?.getAttribute('focusable')).toBe('false');
    expect(toggle.querySelector('svg line')).toBeNull();
    for (const [type, name] of [['text', 'Hide password'], ['password', 'Show password']]) {
      toggle.click(); fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('#reset-password')).toBe(password);
      expect(password.type).toBe(type);
      expect(password.value).toBe('short');
      expect(toggle.getAttribute('aria-label')).toBe(name);
      expect(toggle.textContent.trim()).toBe('');
      expect(toggle.querySelectorAll('svg line')).toHaveLength(type === 'text' ? 1 : 0);
    }
    expect(mock.auth.resetPassword).not.toHaveBeenCalled();
    fill(fixture, 'reset-password', 'synthetic-new-password');
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.resetPassword).toHaveBeenCalledExactlyOnceWith('synthetic-token', 'synthetic-new-password');
    expect(mock.auth.signOut).not.toHaveBeenCalled();
    expect(auth.session()).toEqual(accountOf(session));
    expect(TestBed.inject(Router).url).toBe('/login');
    expect(TestBed.inject(Router).lastSuccessfulNavigation()?.extras.info).toBe('passwordResetComplete');
    expect(TestBed.inject(Router).lastSuccessfulNavigation()?.extras.state).toBeUndefined();
  });

  it('toggles the valid recovery field through its icon without submitting or changing validation/focus', async () => {
    await setup();
    fill(fixture, 'reset-password', 'synthetic-new-password');
    const password: HTMLInputElement = fixture.nativeElement.querySelector('#reset-password');
    const button: HTMLButtonElement = fixture.nativeElement.querySelector('button[aria-controls]');
    const control = fixture.debugElement.query(By.directive(FormGroupDirective)).injector.get(FormGroupDirective).control.get('password')!;
    const before = { value: control.value, errors: control.errors, status: control.status, dirty: control.dirty, touched: control.touched };
    const submit = vi.spyOn(fixture.componentInstance, 'onSubmit');
    button.focus();
    for (const shown of [true, false]) {
      button.querySelector('svg')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      fixture.detectChanges();
      expect(document.activeElement).toBe(button);
      expect(fixture.nativeElement.querySelector('#reset-password')).toBe(password);
      expect(password.type).toBe(shown ? 'text' : 'password');
      expect(password.autocomplete).toBe('new-password');
      expect(password.required).toBe(true);
      expect(button.getAttribute('aria-label')).toBe(shown ? 'Hide password' : 'Show password');
      expect(button.querySelectorAll('svg line')).toHaveLength(shown ? 1 : 0);
      expect({ value: control.value, errors: control.errors, status: control.status, dirty: control.dirty, touched: control.touched }).toEqual(before);
    }
    expect(submit).not.toHaveBeenCalled();
    expect(mock.auth.resetPassword).not.toHaveBeenCalled();
    expect(mock.auth.signIn).not.toHaveBeenCalled();
    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(submit).toHaveBeenCalledTimes(1);
    expect(mock.auth.resetPassword).toHaveBeenCalledExactlyOnceWith('synthetic-token', 'synthetic-new-password');
  });

  it('keeps recovery visibility independent from both ordinary password fields', async () => {
    await setup();
    const login = TestBed.createComponent(Login);
    const register = TestBed.createComponent(Register);
    login.detectChanges(); register.detectChanges();
    const recoveryToggle: HTMLButtonElement = fixture.nativeElement.querySelector('button[aria-controls]');
    recoveryToggle.click(); fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#reset-password').type).toBe('text');
    expect(login.nativeElement.querySelector('#login-password').type).toBe('password');
    expect(register.nativeElement.querySelector('#register-password').type).toBe('password');
    (login.nativeElement.querySelector('button[aria-controls]') as HTMLButtonElement).click();
    recoveryToggle.click(); login.detectChanges(); fixture.detectChanges();
    expect(login.nativeElement.querySelector('#login-password').type).toBe('text');
    expect(fixture.nativeElement.querySelector('#reset-password').type).toBe('password');
    expect(register.nativeElement.querySelector('#register-password').type).toBe('password');
    expect(mock.auth.resetPassword).not.toHaveBeenCalled();
  });

  it('offers another email when the link has no usable token', async () => {
    await setup(null);
    expect(fixture.nativeElement.querySelector('#reset-password')).toBeNull();
    expect(fixture.nativeElement.querySelector('a[href="/forgot-password"]')).toBeTruthy();
    expect(fixture.nativeElement.textContent).toContain('invalid, expired or already used');
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.resetPassword).not.toHaveBeenCalled();
  });

  it.each([[400, false], [0, true], [503, true]])('never repeats a failed update (%s) or shows provider details', async (status, uncertain) => {
    await setup();
    mock.auth.resetPassword.mockRejectedValue(new AuthRequestError(status, 'PRIVATE_DETAIL'));
    fill(fixture, 'reset-password', 'synthetic-new-password');
    await fixture.componentInstance.onSubmit();
    await fixture.componentInstance.onSubmit();
    fixture.detectChanges();
    expect(mock.auth.resetPassword).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.querySelector('#reset-password')).toBeNull();
    expect(fixture.nativeElement.textContent.includes('Unable to confirm')).toBe(uncertain);
    expect(fixture.nativeElement.textContent).not.toContain('PRIVATE_DETAIL');
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('keeps the form when the service asks to wait', async () => {
    await setup();
    mock.auth.resetPassword.mockRejectedValueOnce(new AuthRequestError(429));
    fill(fixture, 'reset-password', 'synthetic-new-password');
    await fixture.componentInstance.onSubmit();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain('Too many requests');
    await fixture.componentInstance.onSubmit();
    expect(TestBed.inject(Router).url).toBe('/login');
  });

  it('blocks duplicate updates and does not navigate after destruction', async () => {
    await setup();
    let resolve!: () => void;
    mock.auth.resetPassword.mockReturnValue(new Promise(done => resolve = done));
    fill(fixture, 'reset-password', 'synthetic-new-password');
    const pending = fixture.componentInstance.onSubmit();
    await fixture.componentInstance.onSubmit();
    expect(mock.auth.resetPassword).toHaveBeenCalledTimes(1);
    fixture.destroy();
    resolve();
    await pending;
    expect(TestBed.inject(Router).url).not.toBe('/login');
  });
});
