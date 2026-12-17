import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { MemberAccess, MemberSignIn } from './members.models';
import { MemberSignInCard } from './member-sign-in-card';

const invited: MemberSignIn = {
  isActive: true,
  status: 'Invited',
  lastSignInAt: null,
  invitationExpiresAt: '2026-12-24T09:00:00Z',
};

describe('MemberSignInCard (REQ-SETUP-005)', () => {
  let http: HttpTestingController;

  function render(signIn: MemberSignIn, options: { canManage?: boolean; isMe?: boolean } = {}) {
    const fixture = TestBed.createComponent(MemberSignInCard);
    fixture.componentRef.setInput('memberId', 'm1');
    fixture.componentRef.setInput('name', 'Riya');
    fixture.componentRef.setInput('email', 'riya@example.com');
    fixture.componentRef.setInput('signIn', signIn);
    fixture.componentRef.setInput('canManage', options.canManage ?? true);
    fixture.componentRef.setInput('isMe', options.isMe ?? false);
    const changes: MemberAccess[] = [];
    fixture.componentInstance.changed.subscribe((access) => changes.push(access));
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement, changes };
  }

  function button(page: HTMLElement, label: string): HTMLButtonElement | undefined {
    return [...page.querySelectorAll('button')].find(
      (element) => element.textContent?.trim() === label,
    );
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the status, link expiry and last sign-in (AC-2, AC-11)', () => {
    const { page } = render(invited);

    expect(page.textContent).toContain('Invited');
    expect(page.textContent).toContain('Link expires 24 Dec 2026');
    expect(page.textContent).toContain('Never');
  });

  it('resends or cancels a pending invitation (AC-5)', async () => {
    const { fixture, page, changes } = render(invited);

    button(page, 'Cancel invitation')!.click();
    const access: MemberAccess = {
      memberId: 'm1',
      ...invited,
      status: 'NotInvited',
      invitationExpiresAt: null,
    };
    http.expectOne({ method: 'DELETE', url: '/api/members/m1/invitation' }).flush(access);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(changes).toEqual([access]);
    expect(page.textContent).toContain(
      'Invitation cancelled. The link in the email no longer works.',
    );
    expect(button(page, 'Resend invitation')).toBeDefined();
  });

  it('says who the invitation went to and until when the link works (AC-2)', async () => {
    const { fixture, page } = render({
      ...invited,
      status: 'NotInvited',
      invitationExpiresAt: null,
    });

    button(page, 'Invite')!.click();
    http
      .expectOne({ method: 'POST', url: '/api/members/m1/invitation' })
      .flush({ memberId: 'm1', ...invited });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.querySelector('[role="status"]')?.textContent).toContain(
      'Invitation sent to Riya (riya@example.com). The link works until 24 Dec 2026.',
    );
  });

  it("shows the API's message when the email is not sent", async () => {
    const { fixture, page } = render({
      ...invited,
      status: 'NotInvited',
      invitationExpiresAt: null,
    });

    button(page, 'Invite')!.click();
    http.expectOne('/api/members/m1/invitation').flush(
      {
        detail: "The invitation email couldn't be sent. Check the email settings and try again.",
      },
      { status: 503, statusText: 'Service Unavailable' },
    );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page.textContent).toContain("The invitation email couldn't be sent.");
  });

  it('asks before making someone inactive (AC-7)', async () => {
    const { fixture, page, changes } = render({
      ...invited,
      status: 'Joined',
      invitationExpiresAt: null,
    });
    const toggle = page.querySelector('input[role="switch"]') as HTMLInputElement;

    toggle.checked = false;
    toggle.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    http.expectNone('/api/members/m1/active');
    expect(toggle.checked).toBe(true);

    button(document.body, 'Make inactive')!.click();
    const access: MemberAccess = {
      memberId: 'm1',
      status: 'Joined',
      isActive: false,
      lastSignInAt: null,
      invitationExpiresAt: null,
    };
    const request = http.expectOne({ method: 'PUT', url: '/api/members/m1/active' });
    expect(request.request.body).toEqual({ active: false });
    request.flush(access);
    await fixture.whenStable();

    expect(changes).toEqual([access]);
  });

  it('does not let you switch yourself off, and hides the controls without Manage logins (AC-1, AC-7)', () => {
    const me = render({ ...invited, status: 'Joined' }, { isMe: true });
    expect((me.page.querySelector('input[role="switch"]') as HTMLInputElement).disabled).toBe(true);
    expect(me.page.textContent).toContain("You can't make yourself inactive.");

    const viewer = render(invited, { canManage: false });
    expect(viewer.page.querySelector('input[role="switch"]')).toBeNull();
    expect(viewer.page.querySelector('button')).toBeNull();
  });
});
