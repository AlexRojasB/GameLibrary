import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';

import { AuthService } from '../../../core/auth/auth.service';
import { PasswordVisibilityIcon } from '../password-visibility-icon';

type PasswordField = 'current' | 'next' | 'confirm';

function passwordChangeRules(group: AbstractControl): ValidationErrors | null {
  const { currentPassword, newPassword, confirmPassword } = (group as FormGroup).getRawValue() as Record<string, string>;
  const errors: ValidationErrors = {};
  if (newPassword && confirmPassword && newPassword !== confirmPassword) errors['mismatch'] = true;
  if (newPassword && currentPassword && newPassword === currentPassword) errors['unchanged'] = true;
  return Object.keys(errors).length ? errors : null;
}

/** GL-08: change the password of the signed-in account. */
@Component({
  selector: 'app-account',
  imports: [ReactiveFormsModule, PasswordVisibilityIcon],
  templateUrl: './account.html',
  styleUrl: '../login/login.scss',
})
export class Account {
  private readonly auth = inject(AuthService);
  private destroyed = false;

  protected readonly email = computed(() => this.auth.session()?.user.email ?? '');
  protected readonly submitting = signal(false);
  protected readonly error = signal('');
  protected readonly success = signal('');
  protected readonly visible = signal<Record<PasswordField, boolean>>({ current: false, next: false, confirm: false });

  protected readonly form = new FormGroup({
    currentPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    newPassword: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(6)] }),
    confirmPassword: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  }, { validators: passwordChangeRules });

  constructor() {
    const subscription = this.auth.subjectChanges.subscribe(() => this.clear());
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      subscription.unsubscribe();
      this.form.reset();
    });
  }

  protected toggle(field: PasswordField): void {
    this.visible.update((state) => ({ ...state, [field]: !state[field] }));
  }

  async onSubmit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.submitting()) return;
    this.submitting.set(true);
    this.error.set('');
    this.success.set('');
    const generation = this.auth.generation();
    try {
      const { currentPassword, newPassword } = this.form.getRawValue();
      const result = await this.auth.changePassword(currentPassword, newPassword);
      if (this.destroyed || generation !== this.auth.generation()) return;
      this.clear();
      this.success.set(result.otherSessionsSignedOut
        ? 'Password updated. Other devices were signed out.'
        : 'Password updated. We could not sign out your other devices; use Log out there if needed.');
    } catch (error) {
      if (this.destroyed) return;
      this.error.set(error instanceof Error ? error.message : 'Unable to update your password. Please try again.');
      this.form.controls.currentPassword.reset();
    } finally {
      this.submitting.set(false);
    }
  }

  private clear(): void {
    this.form.reset();
    this.visible.set({ current: false, next: false, confirm: false });
    this.error.set('');
  }
}
