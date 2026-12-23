import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject, InjectionToken } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';

import { environment } from '../../../environments/environment';

import { AuthService } from './auth.service';

export const API_BASE_URL = new InjectionToken<string>('Game Library API base URL', {
  providedIn: 'root',
  factory: () => environment.apiBaseUrl,
});

export function isApiOrigin(url: string, apiBaseUrl: string): boolean {
  if (!apiBaseUrl) {
    return false;
  }
  try {
    const base = new URL(apiBaseUrl);
    const target = new URL(url, base);
    return target.origin === base.origin;
  } catch {
    return false;
  }
}

export const apiTokenInterceptor: HttpInterceptorFn = (req, next) => {
  const apiBaseUrl = inject(API_BASE_URL);
  if (!isApiOrigin(req.url, apiBaseUrl)) return next(req);

  const send = (token: string | null) =>
    next(token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req);
  const token = inject(AuthService).apiToken();
  if (!(token instanceof Promise)) return send(token);
  return from(token).pipe(
    // Status 0, like any connection failure: a 401 would sign the user out.
    catchError(() => throwError(() => new HttpErrorResponse({ status: 0, url: req.url }))),
    switchMap(send),
  );
};
