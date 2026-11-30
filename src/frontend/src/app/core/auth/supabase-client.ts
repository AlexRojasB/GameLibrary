import { InjectionToken } from '@angular/core';
import { createClient, SupabaseClient } from '@supabase/supabase-js';

import { environment } from '../../../environments/environment';
import { rejectRecoveryCallback } from './auth-startup';

export function createSupabaseClient(): SupabaseClient {
  // Defense at the sole client factory as well as main.ts, before createClient's
  // constructor can start automatic URL detection. Cleanup failure aborts creation.
  const rejected = rejectRecoveryCallback();
  if (!environment.supabaseUrl || !environment.supabaseKey) {
    throw new Error('Supabase client requires environment.supabaseUrl and environment.supabaseKey.');
  }
  return createClient(environment.supabaseUrl, environment.supabaseKey, {
    auth: { detectSessionInUrl: !rejected, debug: false },
  });
}

export const SUPABASE_CLIENT = new InjectionToken<SupabaseClient>('Supabase client');
