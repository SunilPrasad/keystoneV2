import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';

import { MemberDetail, Members } from './members.models';
import { MemberPage } from './member-page';

const rahul: MemberDetail = {
  id: 'm1',
  name: 'Rahul',
  email: 'rahul@example.com',
  joinedDate: '2026-12-01',
  leftDate: null,
  designationId: 'd1',
  designation: 'Pod Manager',
  currentMonth: '2026-12',
  isMe: false,
  canManage: true,
  canViewPay: true,
  weeklyOffChoice: 'TeamDefault',
  weeklyOffDay: 'Tuesday',
  upcomingWeeklyOffChanges: [],
  history: [
    {
      id: 'l2',
      fromMonth: '2027-02',
      untilMonth: null,
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      fixedPay: 45000,
      inPodPay: true,
    },
    {
      id: 'l1',
      fromMonth: '2026-12',
      untilMonth: '2027-01',
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      fixedPay: 40000,
      inPodPay: true,
    },
  ],
  changes: [
    {
      kind: 'RosterChanged',
      fromMonth: '2027-02',
      changedAt: '2026-12-17T10:42:00Z',
      changedBy: 'Asha Admin',
      items: [{ field: 'pay', before: '40000.00', after: '45000.00' }],
    },
  ],
  warnings: [],
  signIn: { isActive: true, status: 'NotInvited', lastSignInAt: null, invitationExpiresAt: null },
  canManageLogins: true,
};

const list: Members = {
  currentMonth: '2026-12',
  canAdd: true,
  members: [],
  pods: [],
  teams: [{ id: 't1', name: 'Rentals', pods: [{ id: 'p1', name: 'Pod A' }] }],
  designations: [
    { id: 'd1', name: 'Pod Manager' },
    { id: 'd2', name: 'Team Head' },
  ],
  canManageLogins: true,
};

describe('MemberPage (REQ-SETUP-003)', () => {
  let http: HttpTestingController;

  async function render(member: MemberDetail = rahul) {
    const fixture = TestBed.createComponent(MemberPage);
    fixture.detectChanges();
    http.expectOne('/api/members/m1').flush(member);
    http.expectOne('/api/members').flush(list);
    // The page waits for both answers together; let that settle before looking.
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: Awaited<ReturnType<typeof render>>) =>
    fixture.nativeElement as HTMLElement;

  function clickText(fixture: Awaited<ReturnType<typeof render>>, label: string) {
    const button = [...page(fixture).querySelectorAll('button')].find(
      (element) => element.textContent?.trim() === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  function set(fixture: Awaited<ReturnType<typeof render>>, selector: string, value: string) {
    const element = page(fixture).querySelector(selector) as HTMLInputElement;
    element.value = value;
    element.dispatchEvent(new Event('input'));
    element.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }

  function submit(fixture: Awaited<ReturnType<typeof render>>, label: string) {
    (page(fixture).querySelector(`form[aria-label="${label}"]`) as HTMLFormElement).requestSubmit();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MemberPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'm1' }) } },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the current details and the change planned for a coming month', async () => {
    const fixture = await render();
    const details = page(fixture).querySelector('section[aria-label="Current details"]');
    const text = details?.textContent ?? '';

    expect(text).toContain('Current details');
    expect(text).toContain('Pod A');
    expect(text).toContain('₹40,000');
    expect(text).toContain('From February 2027:');
    expect(text).toContain('Rentals · Pod A · ₹45,000');
    expect(text).not.toContain('Dec 2026 – Jan 2027');
  });

  it('shows the change history with who made each change (REQ-SETUP-003b AC-3, AC-4)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Change history');
    expect(text).toContain('Change from Feb 2027');
    expect(text).toContain('Pay: ₹40,000 → ₹45,000');
    expect(text).toContain('by Asha Admin');
  });

  it('sends a change from this month or later, with the current line as the starting point (AC-4)', async () => {
    const fixture = await render();
    clickText(fixture, 'Change pay or pod');
    const months = [...page(fixture).querySelectorAll('#change-from option')].map(
      (option) => (option as HTMLOptionElement).value,
    );
    set(fixture, '#change-from', '2027-01');
    set(fixture, '#change-line-pay', '50000');

    expect(months[0]).toBe('2026-12');
    expect(months).not.toContain('2026-11');
    expect(page(fixture).textContent).toContain(
      'From January 2027, Rahul will be in Pod A on ₹50,000. December 2026 stays as it is.',
    );
    submit(fixture, 'Change pay or pod');

    const request = http.expectOne('/api/members/m1/roster');
    expect(request.request.body).toEqual({
      fromMonth: '2027-01',
      line: {
        teamId: 't1',
        podId: 'p1',
        fixedPay: 50000,
        inPodPay: true,
      },
    });
  });

  it('shows the designation and changes it with the details (REQ-SETUP-008 AC-3, AC-5)', async () => {
    const fixture = await render();
    expect(page(fixture).querySelector('section[aria-label="Details"]')?.textContent).toContain(
      'Pod Manager',
    );

    clickText(fixture, 'Edit details');
    const select = page(fixture).querySelector('#edit-designation') as HTMLSelectElement;
    expect(select.value).toBe('d1');
    set(fixture, '#edit-designation', 'd2');
    (page(fixture).querySelector('#edit-name')?.closest('form') as HTMLFormElement).requestSubmit();

    const request = http.expectOne('/api/members/m1');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Rahul',
      email: 'rahul@example.com',
      designationId: 'd2',
    });
  });

  it('offers removal only on the members list', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).not.toContain('Remove from pod');
    expect(text).not.toContain('Remove from company');
  });

  it('shows every field with nothing chosen for someone not in a pod', async () => {
    const fixture = await render({ ...rahul, history: [], changes: [] });
    clickText(fixture, 'Change pay or pod');

    const team = page(fixture).querySelector('#change-line-team') as HTMLSelectElement;
    const pod = page(fixture).querySelector('#change-line-pod') as HTMLSelectElement;
    expect(team.selectedOptions[0].textContent?.trim()).toBe('Choose a team');
    expect(pod.selectedOptions[0].textContent?.trim()).toBe('No pod');
    expect(page(fixture).querySelector('#change-line-position')).toBeNull();
    expect(page(fixture).querySelector('#change-line-pay')).not.toBeNull();
  });

  it('does not offer changes to your own line (AC-2)', async () => {
    const text = page(await render({ ...rahul, isMe: true })).textContent ?? '';

    expect(text).toContain('Ask someone else to change your own pay or pod.');
    expect(text).not.toContain('Change pay or pod');
  });

  it('shows the ₹0 warning the API sends (AC-8)', async () => {
    const warning = "Rahul adds nothing to Pod Pay, so the pod's target won't include them.";

    expect(page(await render({ ...rahul, warnings: [warning] })).textContent).toContain(warning);
  });
});
