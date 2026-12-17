import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { SignInPage } from './sign-in-page';

describe('SignInPage (REQ-PLAT-003)', () => {
  it("shows the API's message for a wrong email or password (AC-2)", async () => {
    TestBed.configureTestingModule({
      imports: [SignInPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SignInPage);
    fixture.detectChanges();
    const page: HTMLElement = fixture.nativeElement;

    const email = page.querySelector('#email') as HTMLInputElement;
    email.value = 'asha@example.com';
    email.dispatchEvent(new Event('input'));
    const password = page.querySelector('#password') as HTMLInputElement;
    password.value = 'wrong-password';
    password.dispatchEvent(new Event('input'));
    (page.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    http.expectOne('/api/auth/antiforgery').flush(null);
    await Promise.resolve();
    http
      .expectOne('/api/auth/sign-in')
      .flush(
        { detail: 'Email or password is incorrect.' },
        { status: 401, statusText: 'Unauthorized' },
      );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'Email or password is incorrect.',
    );
    http.verify();
  });

  it('links to forgot password (REQ-SETUP-006)', () => {
    TestBed.configureTestingModule({
      imports: [SignInPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const fixture = TestBed.createComponent(SignInPage);
    fixture.detectChanges();

    const link = (fixture.nativeElement as HTMLElement).querySelector('a[href="/forgot-password"]');
    expect(link?.textContent?.trim()).toBe('Forgot password?');
  });
});
