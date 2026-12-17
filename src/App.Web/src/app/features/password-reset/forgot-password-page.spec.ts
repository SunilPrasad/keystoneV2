import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { ForgotPasswordPage } from './forgot-password-page';

describe('ForgotPasswordPage (REQ-SETUP-006)', () => {
  let http: HttpTestingController;

  function render() {
    const fixture = TestBed.createComponent(ForgotPasswordPage);
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function submit(fixture: { detectChanges(): void }, page: HTMLElement, email: string) {
    const input = page.querySelector('#forgot-email') as HTMLInputElement;
    input.value = email;
    input.dispatchEvent(new Event('input'));
    (page.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends the email and shows the same answer whatever the email (AC-1)', async () => {
    const { fixture, page } = render();

    submit(fixture, page, ' riya@example.com ');
    http.expectOne('/api/auth/antiforgery').flush(null);
    await new Promise((resolve) => setTimeout(resolve));
    const request = http.expectOne({ method: 'POST', url: '/api/auth/forgot-password' });
    expect(request.request.body).toEqual({ email: 'riya@example.com' });
    request.flush({ message: "If this email has a Keystone account, we've sent a reset link." });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.querySelector('[role="status"]')?.textContent).toContain(
      "If this email has a Keystone account, we've sent a reset link.",
    );
  });

  it('asks for an email before sending', () => {
    const { fixture, page } = render();

    submit(fixture, page, 'not-an-email');

    expect(page.textContent).toContain('Enter your email.');
  });
});
