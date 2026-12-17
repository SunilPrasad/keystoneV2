import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { Members } from './members.models';
import { MembersPage } from './members-page';

const screen: Members = {
  currentMonth: '2026-12',
  canAdd: true,
  members: [
    {
      id: 'm1',
      name: 'Rahul',
      email: 'rahul@example.com',
      joinedDate: '2026-04-01',
      leftDate: null,
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      designationId: 'd1',
      designation: 'Pod Manager',
      fixedPay: 45000,
      inPodPay: true,
      weeklyOffDay: 'Sunday',
      isMe: false,
      canManage: true,
      signIn: {
        isActive: true,
        status: 'Joined',
        lastSignInAt: '2026-12-16T09:30:00Z',
        invitationExpiresAt: null,
      },
    },
    {
      id: 'm2',
      name: 'Meera',
      email: 'meera@example.com',
      joinedDate: '2026-04-01',
      leftDate: null,
      teamId: 't1',
      teamName: 'Rentals',
      podId: null,
      podName: null,
      designationId: null,
      designation: null,
      fixedPay: 90000,
      inPodPay: false,
      weeklyOffDay: 'Tuesday',
      isMe: false,
      canManage: true,
      signIn: {
        isActive: true,
        status: 'NotInvited',
        lastSignInAt: null,
        invitationExpiresAt: null,
      },
    },
    {
      id: 'm3',
      name: 'Arjun',
      email: 'arjun@example.com',
      joinedDate: '2026-08-01',
      leftDate: null,
      teamId: 't2',
      teamName: 'ISD',
      podId: 'p9',
      podName: 'Pod A',
      designationId: null,
      designation: null,
      fixedPay: 0,
      inPodPay: true,
      weeklyOffDay: 'Tuesday',
      isMe: false,
      canManage: true,
      signIn: {
        isActive: true,
        status: 'Invited',
        lastSignInAt: null,
        invitationExpiresAt: '2026-12-24T09:00:00Z',
      },
    },
  ],
  pods: [
    {
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      podPay: 70000,
      warnings: [],
    },
    {
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p2',
      podName: 'Pod B',
      podPay: 0,
      warnings: [],
    },
  ],
  teams: [
    {
      id: 't1',
      name: 'Rentals',
      pods: [
        { id: 'p1', name: 'Pod A' },
        { id: 'p2', name: 'Pod B' },
      ],
    },
  ],
  designations: [
    { id: 'd1', name: 'Pod Manager' },
    { id: 'd2', name: 'Sales Coordinator' },
  ],
  canManageLogins: true,
};

describe('MembersPage (REQ-SETUP-003)', () => {
  let http: HttpTestingController;

  async function render(data: Members = screen) {
    const fixture = TestBed.createComponent(MembersPage);
    fixture.detectChanges();
    http.expectOne('/api/members').flush(data);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: Awaited<ReturnType<typeof render>>) =>
    fixture.nativeElement as HTMLElement;

  function set(fixture: Awaited<ReturnType<typeof render>>, selector: string, value: string) {
    const element = page(fixture).querySelector(selector) as HTMLInputElement | HTMLSelectElement;
    element.value = value;
    element.dispatchEvent(new Event(element instanceof HTMLSelectElement ? 'change' : 'input'));
    fixture.detectChanges();
  }

  function clickText(fixture: Awaited<ReturnType<typeof render>>, label: string) {
    const button = [...page(fixture).querySelectorAll('button')].find(
      (element) => element.textContent?.trim() === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  /** The list opens on the first team by name (ISD); most checks are about Rentals. */
  async function renderRentals() {
    const fixture = await render();
    set(fixture, '#team-filter', 't1');
    return fixture;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MembersPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists members with their pod, designation and pay, and each pod with its Pod Pay (AC-7, REQ-SETUP-008 AC-5)', async () => {
    const text = page(await renderRentals()).textContent ?? '';

    expect(text).toContain('Rahul');
    expect(text).toContain('Pod A');
    expect(text).toContain('Pod Manager');
    expect(text).not.toContain('ASM');
    expect(text).toContain('₹45,000');
    expect(text).toContain('₹70,000');
  });

  it('shows roster details for each member (REQ-SETUP-003b AC-1)', async () => {
    const text = page(await renderRentals()).textContent ?? '';

    expect(text).toContain('In Pod Pay');
    expect(text).toContain('Sunday');
    expect(text).not.toContain('1 Apr 2026'); // the joining date is on the member's page
    expect(text).not.toContain('rahul@example.com');
  });

  it('shows one team at a time, with just the pod name, and can keep only members in a pod', async () => {
    const fixture = await render();
    const names = () =>
      [...page(fixture).querySelectorAll('tbody a')].map((link) => link.textContent?.trim());
    const select = page(fixture).querySelector('#team-filter') as HTMLSelectElement;

    expect(select.value).toBe('t2'); // ISD comes first by name
    expect(names()).toEqual(['Arjun']);

    set(fixture, '#team-filter', 't1');
    expect(names()).toEqual(['Rahul', 'Meera']);
    expect(page(fixture).querySelector('tbody')?.textContent).not.toContain('Whole team');

    const podOnly = page(fixture).querySelector('input[type=checkbox]') as HTMLInputElement;
    podOnly.click();
    fixture.detectChanges();
    expect(names()).toEqual(['Rahul']);
  });

  it('hides pay when the API sends none (AC-1)', async () => {
    const hidden: Members = {
      ...screen,
      canAdd: false,
      members: screen.members.map((person) => ({ ...person, fixedPay: null })),
      pods: screen.pods.map((pod) => ({ ...pod, podPay: null })),
    };
    const text = page(await render(hidden)).textContent ?? '';

    expect(text).not.toContain('₹');
    expect(text).not.toContain('Add member');
  });

  it('adds a member with a designation and a pod place from a chosen month (AC-3, REQ-SETUP-008 AC-3)', async () => {
    const fixture = await render();
    clickText(fixture, 'Add member');
    set(fixture, '#member-name', 'Priya');
    set(fixture, '#member-email', 'priya@example.com');
    set(fixture, '#new-line-team', 't1');
    set(fixture, '#member-start', '2027-01');
    set(fixture, '#member-designation', 'd2');
    expect(
      (page(fixture).querySelector('input[formcontrolname=inPodPay]') as HTMLInputElement).disabled,
    ).toBe(true);
    set(fixture, '#new-line-pod', 'p1');
    set(fixture, '#new-line-pay', '18000');
    const tick = page(fixture).querySelector('input[formcontrolname=inPodPay]') as HTMLInputElement;
    expect(tick.disabled).toBe(false);
    expect(tick.checked).toBe(false);
    tick.click();
    fixture.detectChanges();

    (
      page(fixture).querySelector('form[aria-label="Add member"]') as HTMLFormElement
    ).requestSubmit();

    const request = http.expectOne('/api/members');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      name: 'Priya',
      email: 'priya@example.com',
      firstLine: {
        teamId: 't1',
        podId: 'p1',
        fixedPay: 18000,
        inPodPay: true,
      },
      startMonth: '2027-01',
      designationId: 'd2',
    });
  });

  it('adds someone outside sales with no roster line when Team is left empty', async () => {
    const fixture = await render();
    clickText(fixture, 'Add member');
    set(fixture, '#member-name', 'Kiran');
    set(fixture, '#member-email', 'kiran@example.com');

    expect(page(fixture).querySelector('#new-line-pod')).toBeNull();
    expect(page(fixture).textContent).not.toContain('No team');
    expect(page(fixture).textContent).not.toContain('Works in a team');
    (
      page(fixture).querySelector('form[aria-label="Add member"]') as HTMLFormElement
    ).requestSubmit();

    expect(http.expectOne('/api/members').request.body).toEqual({
      name: 'Kiran',
      email: 'kiran@example.com',
      firstLine: null,
      startMonth: null,
      designationId: null,
    });
  });

  it('removes ticked members from their pod after confirming in a dialog (AC-5)', async () => {
    const fixture = await renderRentals();
    const remove = () =>
      [...page(fixture).querySelectorAll('button')].find(
        (button) => button.textContent?.trim() === 'Remove from pod',
      ) as HTMLButtonElement;
    expect(remove().disabled).toBe(true);

    const tick = page(fixture).querySelector(
      'input[aria-label="Select Rahul"]',
    ) as HTMLInputElement;
    tick.click();
    fixture.detectChanges();
    expect(page(fixture).textContent).toContain('1 selected');
    remove().click();
    fixture.detectChanges();
    await fixture.whenStable();

    const dialog = document.querySelector('[data-slot="alert-dialog-content"]') as HTMLElement;
    expect(dialog.textContent).toContain('Remove Rahul from their pod?');
    expect(dialog.textContent).toContain(
      'Rahul will stay in the company and be in no pod from January 2027. December 2026 still counts them',
    );
    (
      [...dialog.querySelectorAll('button')].find(
        (button) => button.textContent?.trim() === 'Remove from pod',
      ) as HTMLButtonElement
    ).click();

    const request = http.expectOne('/api/members/m1/remove-from-pod');
    expect(request.request.method).toBe('POST');
    request.flush({});
    await new Promise((resolve) => setTimeout(resolve));
    http.expectOne('/api/members').flush(screen);
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain(
      'Removed 1 member from their pod from January 2027.',
    );
  });

  it('cannot tick yourself or members you do not manage', async () => {
    const fixture = await render({
      ...screen,
      members: screen.members.map((member, index) =>
        index === 0 ? { ...member, isMe: true } : { ...member, canManage: false },
      ),
    });

    expect(page(fixture).querySelector('input[aria-label^="Select"]')).toBeNull();
    expect(page(fixture).textContent).not.toContain('Remove from company');
  });

  it("shows each member's sign-in status and last sign-in (REQ-SETUP-005 AC-1, AC-11)", async () => {
    const fixture = await renderRentals();
    const text = page(fixture).textContent ?? '';

    expect(text).toContain('Joined');
    expect(text).toContain('Not invited');
    expect(text).toContain('Last sign-in: Never');
    expect(text).toContain('Last sign-in: 16 Dec 2026');
  });

  it('invites from the list and shows the new status (REQ-SETUP-005 AC-1)', async () => {
    const fixture = await renderRentals();
    expect(page(fixture).querySelector('button[aria-label="Invite Rahul"]')).toBeNull();

    (page(fixture).querySelector('button[aria-label="Invite Meera"]') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/members/m2/invitation' }).flush({
      memberId: 'm2',
      status: 'Invited',
      isActive: true,
      lastSignInAt: null,
      invitationExpiresAt: '2026-12-24T09:00:00Z',
    });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain(
      'Invitation sent to Meera (meera@example.com). The link works until 24 Dec 2026.',
    );
    expect(page(fixture).querySelector('button[aria-label="Invite Meera"]')).toBeNull();
  });

  it('hides Invite from people without Manage logins (REQ-SETUP-005 AC-1)', async () => {
    const fixture = await render({ ...screen, canManageLogins: false });
    set(fixture, '#team-filter', 't1');

    expect(page(fixture).querySelector('button[aria-label^="Invite"]')).toBeNull();
    expect(page(fixture).textContent).toContain('Not invited');
  });
});
