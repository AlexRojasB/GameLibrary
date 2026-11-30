import { defineConfig } from '@playwright/test';
import base from './playwright.config';

// Frontend-only release checks. Every API/Auth response is mocked in the specs;
// do not start the backend, PostgreSQL, migrations, Steam fixtures or providers.
export default defineConfig({
  ...base,
  testMatch: ['recovery-rejection.spec.ts', 'back-navigation.spec.ts'],
  retries: 0,
  webServer: {
    command: 'npm run start:e2e',
    url: 'http://127.0.0.1:4200',
    reuseExistingServer: false,
    timeout: 120_000,
  },
});
