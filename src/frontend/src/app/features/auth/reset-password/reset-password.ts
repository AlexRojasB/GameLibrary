import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AUTH_CLIENT, AuthRequestError } from '../../../core/auth/auth-client';
import { RECOVERY_TOKEN } from '../../../core/auth/password-recovery';
import { PasswordVisibilityIcon } from '../password-visibility-icon';

@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink, PasswordVisibilityIcon],
  templateUrl: './reset-password.html',
  styleUrl: '../login/login.scss',
})
export class ResetPassword {
  private readonly client = inject(AUTH_CLIENT);
  private readonly router = inject(Router);
  private destroyed = false;
  /** Single use and checked by the service only when the new password is sent. */
  protected readonly token = signal(inject(RECOVERY_TOKEN)());
  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly passwordVisible = signal(false);
  protected readonly form = new FormGroup({
    password: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(8)] }),
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.destroyed = true; this.token.set(null); this.form.reset(); });
  }

  async onSubmit(): Promise<void> {
    this.form.markAllAsTouched();
    const token = this.token();
    if (!token || this.form.invalid || this.submitting()) return;
    this.submitting.set(true);
    this.error.set('');
    try {
      // Neither uses nor changes the session of whoever is signed in on this device.
      await this.client.resetPassword(token, this.form.controls.password.value);
      if (!this.destroyed) await this.router.navigateByUrl('/login', { replaceUrl: true, info: 'passwordResetComplete' });
    } catch (error) {
      if (this.destroyed) return;
      const status = error instanceof AuthRequestError ? error.status : 0;
      if (status === 429) {
        this.error.set('Too many requests. Please wait before trying again.');
        return;
      }
      // Never repeat an update whose outcome is unknown.
      this.token.set(null);
      this.form.reset();
      this.passwordVisible.set(false);
      if (status < 400 || status >= 500) {
        this.error.set('Unable to confirm the password update. Try signing in or request another reset email.');
      }
    } finally {
      if (!this.destroyed) this.submitting.set(false);
    }
  }
}
