import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';
import { getRememberedEmail, setRememberedEmail } from '../../../core/auth/remembered-account';
import { isSessionRemembered } from '../../../core/auth/supabase-client';
import { PasswordVisibilityIcon } from '../password-visibility-icon';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, PasswordVisibilityIcon],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly passwordResetComplete = this.router.currentNavigation()?.extras.info === 'passwordResetComplete';

  private readonly rememberedEmail = getRememberedEmail();

  protected readonly form = new FormGroup({
    email: new FormControl(this.rememberedEmail, { nonNullable: true, validators: [Validators.required, Validators.email] }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    // GL-06: two distinct, independent choices.
    rememberSession: new FormControl(isSessionRemembered(), { nonNullable: true }),
    rememberEmail: new FormControl(this.rememberedEmail !== '', { nonNullable: true }),
  });

  constructor() {
    // Opting out forgets the stored email immediately, even without signing in.
    this.form.controls.rememberEmail.valueChanges.subscribe((remember) => {
      if (!remember) setRememberedEmail(null);
    });
  }

  protected readonly submitting = signal(false);
  protected readonly passwordVisible = signal(false);
  protected readonly error = signal('');

  async onSubmit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      return;
    }
    this.submitting.set(true);
    this.error.set('');
    try {
      const { email, password, rememberSession, rememberEmail } = this.form.getRawValue();
      await this.auth.signIn(email, password, rememberSession);
      setRememberedEmail(rememberEmail ? email : null);
      await this.router.navigateByUrl('/', { replaceUrl: true });
    } catch (error) {
      this.error.set(error instanceof Error ? error.message : 'Unable to log in. Please try again.');
    } finally {
      this.submitting.set(false);
    }
  }
}
