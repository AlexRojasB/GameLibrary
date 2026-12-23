import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { captureRecoveryToken, RECOVERY_TOKEN } from './app/core/auth/password-recovery';

const recoveryToken = captureRecoveryToken();
bootstrapApplication(App, { ...appConfig, providers: [...appConfig.providers, { provide: RECOVERY_TOKEN, useValue: recoveryToken }] })
  .catch((err) => console.error(err));
