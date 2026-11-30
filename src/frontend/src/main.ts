import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { rejectRecoveryCallback } from './app/core/auth/auth-startup';

rejectRecoveryCallback();
bootstrapApplication(App, appConfig)
  .catch(() => console.error('Unable to start Game Library.'));
