import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from './core/auth/auth.service';
import { UpdateNotice } from './core/update/update-notice';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, UpdateNotice],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly auth = inject(AuthService);
  protected readonly router = inject(Router);

  protected readonly signingOut = signal(false);
  protected readonly signOutError = signal('');
  protected readonly email = computed(() => this.auth.session()?.user.email ?? '');
  /** GL-35: a 44px account button with the email's first letter. */
  protected readonly accountInitial = computed(() => (this.email().trim()[0] ?? 'A').toUpperCase());

  protected get showShell(): boolean {
    const path = this.router.url.split('?')[0];
    return !['/login', '/register', '/health', '/forgot-password', '/reset-password'].includes(path);
  }

  /** GL-21: logo and name above the sign-in, register and password pages (not /health). */
  protected get showAuthBrand(): boolean {
    return !this.showShell && this.router.url.split('?')[0] !== '/health';
  }

  protected isManageActive(): boolean {
    const path = this.router.url.split('?')[0];
    return ['/manage', '/manage/steam', '/video-games', '/board-games', '/platforms'].some((route) => path.startsWith(route));
  }

  protected async onLogout(): Promise<void> {
    this.signingOut.set(true);
    this.signOutError.set('');
    try {
      await this.auth.signOut();
      await this.router.navigateByUrl('/login');
    } catch {
      this.signOutError.set('You are still signed in. Check your connection and try again.');
    } finally {
      this.signingOut.set(false);
    }
  }
}
