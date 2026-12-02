import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { Account } from './account';
import { AuthService } from '../../../core/auth/auth.service';
import { SUPABASE_CLIENT } from '../../../core/auth/supabase-client';
import { createMockSupabase, createTestSession } from '../../../core/auth/testing/supabase-client.mock';

describe('Account (GL-08 change password)', () => {
  let fixture: ComponentFixture<Account>;
  let mock: ReturnType<typeof createMockSupabase>;

  async function setup(): Promise<void> {
    const session = createTestSession();
    mock = createMockSupabase(session);
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session, user: session.user }, error: null });
    mock.auth.updateUser.mockResolvedValue({ data: { user: session.user }, error: null });
    mock.auth.signOut.mockResolvedValue({ error: null });
    TestBed.configureTestingModule({
      imports: [Account],
      providers: [provideRouter([]), { provide: SUPABASE_CLIENT, useValue: mock.client }],
    });
    await TestBed.inject(AuthService).initialize();
    fixture = TestBed.createComponent(Account);
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const input = (id: string) => el().querySelector(`#${id}`) as HTMLInputElement;

  function fill(current: string, next: string, confirm: string): void {
    for (const [id, value] of [['account-current-password', current], ['account-new-password', next], ['account-confirm-password', confirm]]) {
      input(id).value = value;
      input(id).dispatchEvent(new Event('input'));
    }
    fixture.detectChanges();
  }

  async function submit(): Promise<void> {
    (el().querySelector('button[type="submit"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('shows the signed-in account and hidden password fields', async () => {
    await setup();
    expect(el().textContent).toContain('user@example.com');
    for (const id of ['account-current-password', 'account-new-password', 'account-confirm-password']) {
      expect(input(id).type).toBe('password');
    }
    (el().querySelector('[aria-controls="account-new-password"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(input('account-new-password').type).toBe('text');
    expect(input('account-current-password').type).toBe('password');
  });

  it('validates required, minimum length, confirmation and a different password without calling Supabase', async () => {
    await setup();
    await submit();
    expect(el().textContent).toContain('Enter your current password.');

    fill('old-secret', 'short', 'short');
    await submit();
    expect(el().textContent).toContain('New password must be at least 6 characters.');

    fill('old-secret', 'new-secret', 'other-secret');
    await submit();
    expect(el().textContent).toContain('Passwords do not match.');

    fill('old-secret', 'old-secret', 'old-secret');
    await submit();
    expect(el().textContent).toContain('New password must be different from your current password.');

    expect(mock.auth.signInWithPassword).not.toHaveBeenCalled();
    expect(mock.auth.updateUser).not.toHaveBeenCalled();
  });

  it('changes the password, clears the form and confirms other devices were signed out', async () => {
    await setup();
    fill('old-secret', 'new-secret', 'new-secret');
    await submit();

    expect(mock.auth.updateUser).toHaveBeenCalledTimes(1);
    expect(el().querySelector('[role="status"]')?.textContent).toContain('Password updated. Other devices were signed out.');
    expect(input('account-current-password').value).toBe('');
    expect(input('account-new-password').value).toBe('');
    expect(input('account-confirm-password').value).toBe('');
  });

  it('shows a safe error and clears only the current password when it is wrong', async () => {
    await setup();
    mock.auth.signInWithPassword.mockResolvedValue({ data: { session: null, user: null }, error: { message: 'Invalid login credentials' } });
    fill('wrong-secret', 'new-secret', 'new-secret');
    await submit();

    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Current password is incorrect.');
    expect(input('account-current-password').value).toBe('');
    expect(input('account-new-password').value).toBe('new-secret');
    expect(mock.auth.updateUser).not.toHaveBeenCalled();
  });

  it('blocks duplicate submissions while updating', async () => {
    await setup();
    let resolve!: (value: unknown) => void;
    mock.auth.updateUser.mockReturnValue(new Promise((r) => { resolve = r; }));
    fill('old-secret', 'new-secret', 'new-secret');
    const button = el().querySelector('button[type="submit"]') as HTMLButtonElement;
    button.click();
    await Promise.resolve();
    await Promise.resolve();
    fixture.detectChanges();
    button.click();
    resolve({ data: { user: createTestSession().user }, error: null });
    await fixture.whenStable();
    expect(mock.auth.signInWithPassword).toHaveBeenCalledTimes(1);
    expect(mock.auth.updateUser).toHaveBeenCalledTimes(1);
  });
});
