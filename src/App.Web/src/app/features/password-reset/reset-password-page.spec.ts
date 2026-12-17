import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';

import { ResetPasswordPage } from './reset-password-page';

describe('ResetPasswordPage (REQ-SETUP-006)', () => {
  let http: HttpTestingController;

  async function render(answer: (request: ReturnType<HttpTestingController['expectOne']>) => void) {
    const fixture = TestBed.createComponent(ResetPasswordPage);
    fixture.componentRef.setInput('token', 'reset-token');
    fixture.detectChanges();
    answer(http.expectOne('/api/auth/reset-password/reset-token'));
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function submit(fixture: { detectChanges(): void }, page: HTMLElement, password: string) {
    const input = page.querySelector('#reset-password') as HTMLInputElement;
    input.value = password;
    input.dispatchEvent(new Event('input'));
    (page.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  const tick = () => new Promise((resolve) => setTimeout(resolve));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows whose password it is and that other devices are signed out (REQ-SETUP-007)', async () => {
    const { page } = await render((request) =>
      request.flush({ email: 'riya@example.com', minimumPasswordLength: 10 }),
    );

    expect(page.textContent).toContain('For riya@example.com');
    expect(page.textContent).toContain(
      "At least 10 characters. You'll be signed out on your other devices.",
    );
  });

  it('asks for at least 10 characters before sending (AC-5)', async () => {
    const { fixture, page } = await render((request) =>
      request.flush({ email: 'riya@example.com', minimumPasswordLength: 10 }),
    );

    submit(fixture, page, 'short');

    expect(page.textContent).toContain('Choose a password of at least 10 characters.');
  });

  it('saves, signs in and goes home (AC-3)', async () => {
    const { fixture, page } = await render((request) =>
      request.flush({ email: 'riya@example.com', minimumPasswordLength: 10 }),
    );
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    submit(fixture, page, 'a-brand-new-password');
    http.expectOne('/api/auth/antiforgery').flush(null);
    await tick();
    const reset = http.expectOne({ method: 'POST', url: '/api/auth/reset-password/reset-token' });
    expect(reset.request.body).toEqual({ password: 'a-brand-new-password' });
    reset.flush(null, { status: 204, statusText: 'No Content' });
    await tick();
    http
      .expectOne('/api/auth/me')
      .flush({ memberId: 'm1', name: 'Riya', email: null, permissions: {} });
    await tick();

    expect(navigate).toHaveBeenCalledWith(['/']);
  });

  it("shows the API's message when the new password is the current one (AC-5)", async () => {
    const { fixture, page } = await render((request) =>
      request.flush({ email: 'riya@example.com', minimumPasswordLength: 10 }),
    );

    submit(fixture, page, 'the-same-old-password');
    http.expectOne('/api/auth/antiforgery').flush(null);
    await tick();
    http
      .expectOne('/api/auth/reset-password/reset-token')
      .flush(
        { detail: 'Choose a password different from your current one.' },
        { status: 400, statusText: 'Bad Request' },
      );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.textContent).toContain('Choose a password different from your current one.');
  });

  it('offers a new link when this one has expired or was used (AC-3, AC-4)', async () => {
    const { page } = await render((request) =>
      request.flush(
        { detail: 'This reset link has expired or was already used. Ask for a new one.' },
        { status: 404, statusText: 'Not Found' },
      ),
    );

    expect(page.textContent).toContain('This reset link has expired or was already used.');
    expect(page.querySelector('a[href="/forgot-password"]')).not.toBeNull();
    expect(page.querySelector('form')).toBeNull();
  });
});
