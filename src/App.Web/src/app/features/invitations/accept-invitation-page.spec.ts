import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';

import { AcceptInvitationPage } from './accept-invitation-page';
import { Invitation } from './invitations.api';

const invitation: Invitation = {
  name: 'Riya',
  email: 'riya@example.com',
  companyName: 'LHS',
  minimumPasswordLength: 10,
};

describe('AcceptInvitationPage (REQ-SETUP-005)', () => {
  let http: HttpTestingController;

  async function render(answer: (request: ReturnType<HttpTestingController['expectOne']>) => void) {
    const fixture = TestBed.createComponent(AcceptInvitationPage);
    fixture.componentRef.setInput('token', 'secret-token');
    fixture.detectChanges();
    answer(http.expectOne('/api/invitations/secret-token'));
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  function type(fixture: { detectChanges(): void }, page: HTMLElement, value: string) {
    const input = page.querySelector('#invite-password') as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the company and the invited email, which cannot be changed (AC-4)', async () => {
    const { page } = await render((request) => request.flush(invitation));

    expect(page.textContent).toContain('Join LHS');
    const email = page.querySelector('#invite-email') as HTMLInputElement;
    expect(email.value).toBe('riya@example.com');
    expect(email.readOnly).toBe(true);
  });

  it('asks for at least 10 characters before sending (AC-4)', async () => {
    const { fixture, page } = await render((request) => request.flush(invitation));

    type(fixture, page, 'short');
    (page.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(page.textContent).toContain('Choose a password of at least 10 characters.');
  });

  it('accepts, signs in and goes home (AC-3)', async () => {
    const { fixture, page } = await render((request) => request.flush(invitation));
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    type(fixture, page, 'a-long-new-password');
    (page.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    http.expectOne('/api/auth/antiforgery').flush(null);
    await new Promise((resolve) => setTimeout(resolve));
    const accept = http.expectOne({ method: 'POST', url: '/api/invitations/secret-token/accept' });
    expect(accept.request.body).toEqual({ password: 'a-long-new-password' });
    accept.flush(null, { status: 204, statusText: 'No Content' });
    await new Promise((resolve) => setTimeout(resolve));
    http
      .expectOne('/api/auth/me')
      .flush({ memberId: 'm1', name: 'Riya', email: null, permissions: {} });
    await new Promise((resolve) => setTimeout(resolve));

    expect(navigate).toHaveBeenCalledWith(['/']);
  });

  it("shows the API's message for a used or expired link (AC-5)", async () => {
    const { page } = await render((request) =>
      request.flush(
        {
          detail:
            'This invitation link has expired or was already used. Ask your admin for a new one.',
        },
        { status: 404, statusText: 'Not Found' },
      ),
    );

    expect(page.textContent).toContain('This invitation link has expired or was already used.');
    expect(page.querySelector('form')).toBeNull();
  });
});
