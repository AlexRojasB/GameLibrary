import { ApplicationConfig, inject, Injector, provideEnvironmentInitializer, provideBrowserGlobalErrorListeners, isDevMode } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withViewTransitions } from '@angular/router';

import { routes } from './app.routes';
import { provideServiceWorker } from '@angular/service-worker';
import { SUPABASE_CLIENT, createSupabaseClient } from './core/auth/supabase-client';
import { apiTokenInterceptor } from './core/auth/token.interceptor';
import { SteamLinkFlow } from './features/manage/steam/steam-link-flow';
import { BackNavigation } from './core/navigation/back-navigation';
import { updateWritesInterceptor } from './core/update/update-safety';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(withInterceptors([apiTokenInterceptor, updateWritesInterceptor])),
    provideRouter(routes, withViewTransitions({ skipInitialTransition: true })),
    provideEnvironmentInitializer(() => { inject(BackNavigation); }),
    { provide: SUPABASE_CLIENT, useFactory: createSupabaseClient },
    // Observe logout/subject changes even away from the Steam feature route.
    provideEnvironmentInitializer(() => { inject(SteamLinkFlow); }),
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
    // Spec 026: notice when a new version is ready; never reloads on its own.
    // Loaded lazily to keep it out of the initial bundle.
    provideEnvironmentInitializer(() => {
      const injector = inject(Injector);
      void import('./core/update/app-update').then(({ AppUpdate }) => injector.get(AppUpdate).start());
    }),
  ],
};
