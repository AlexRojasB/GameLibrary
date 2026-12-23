import { Component } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Register } from './register';
import { AUTH_CLIENT, AuthRequestError } from '../../../core/auth/auth-client';
import { createMockAuthClient, createTestSession } from '../../../core/auth/testing/auth-client.mock';

@Component({ template: '' })
class DummyComponent {}

describe('Register', () => {
  let fixture: ComponentFixture<Register>;

  function configure(outcome: 'unconfirmed' | 'usable' | 'taken'): Router {
    const mock = createMockAuthClient();
    mock.auth.signUp.mockImplementation(async () => {
      if (outcome === 'taken') throw new AuthRequestError(422, 'USER_ALREADY_EXISTS');
      if (outcome === 'usable') mock.auth.getSession.mockResolvedValue(createTestSession());
    });
    TestBed.configureTestingModule({
      imports: [Register, DummyComponent],
      providers: [
        provideRouter([
          { path: 'register', component: Register },
          { path: '', component: DummyComponent },
        ]),
        { provide: AUTH_CLIENT, useValue: mock.client },
      ],
    });
    fixture = TestBed.createComponent(Register);
    fixture.detectChanges();
    return TestBed.inject(Router);
  }

  async function submit(email: string, password: string): Promise<void> {
    const emailInput = fixture.nativeElement.querySelector('#register-email') as HTMLInputElement;
    emailInput.value = email;
    emailInput.dispatchEvent(new Event('input'));
    const passwordInput = fixture.nativeElement.querySelector('#register-password') as HTMLInputElement;
    passwordInput.value = password;
    passwordInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    const button = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
    button.click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('shows a confirmation notice when email confirmation is required', async () => {
    const router = configure('unconfirmed');
    await router.navigateByUrl('/register');

    await submit('new@example.com', 'password');

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Check your email');
    expect(router.url).toBe('/register');
  });

  it('authenticates and navigates home when the session is immediately usable', async () => {
    const router = configure('usable');
    await router.navigateByUrl('/register');

    await submit('new@example.com', 'password');

    expect(router.url).toBe('/');
  });

  it('shows a normalized error on failed registration', async () => {
    const router = configure('taken');
    await router.navigateByUrl('/register');

    await submit('taken@example.com', 'password');

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('An account with this email already exists.');
    expect(router.url).toBe('/register');
  });
});