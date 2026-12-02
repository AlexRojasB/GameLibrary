import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, DestroyRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, FormGroup } from '@angular/forms';
import { provideRouter, Router } from '@angular/router';

import { UpdateSafety, updateWritesInterceptor } from './update-safety';

@Component({ template: '' })
class Blank {}

describe('UpdateSafety (spec 026)', () => {
  let safety: UpdateSafety;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', component: Blank }]),
        provideHttpClient(withInterceptors([updateWritesInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    safety = TestBed.inject(UpdateSafety);
    router = TestBed.inject(Router);
  });

  it('is safe on ordinary routes, including the Picker', async () => {
    await router.navigateByUrl('/random-picker');
    expect(safety.safe()).toBe(true);
  });

  it.each(['/forgot-password', '/reset-password', '/manage/steam?steamLink=review'])('is not safe on %s', async url => {
    await router.navigateByUrl(url);
    expect(safety.safe()).toBe(false);
  });

  it('is not safe while a save, log or upload request is in flight', () => {
    const http = TestBed.inject(HttpClient);
    const backend = TestBed.inject(HttpTestingController);
    http.get('/api/games').subscribe();
    expect(safety.safe()).toBe(true);
    http.post('/api/play-log', {}).subscribe();
    expect(safety.safe()).toBe(false);
    backend.expectOne('/api/play-log').flush({});
    backend.expectOne('/api/games').flush([]);
    expect(safety.safe()).toBe(true);
  });

  it('tracks dirty forms and releases holds when their owner is destroyed', () => {
    const destroyed: (() => void)[] = [];
    const destroyRef = { onDestroy: (fn: () => void) => { destroyed.push(fn); return () => undefined; }, destroyed: false } as unknown as DestroyRef;
    const form = new FormGroup({ name: new FormControl('') });
    TestBed.runInInjectionContext(() => safety.trackForm(form, destroyRef));
    expect(safety.safe()).toBe(true);
    form.markAsDirty();
    expect(safety.safe()).toBe(false);
    form.markAsPristine();
    expect(safety.safe()).toBe(true);

    const busy = signal(true);
    safety.hold(busy, destroyRef);
    expect(safety.safe()).toBe(false);
    destroyed.forEach(fn => fn());
    expect(safety.safe()).toBe(true);
  });
});
