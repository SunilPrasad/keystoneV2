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
  joinedDate: '2026-04-01',
  leftDate: null,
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
      fromMonth: '2026-11',
      untilMonth: null,
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      position: 'Manager',
      fixedPay: 45000,
      inPodPay: true,
      canCloseDeals: true,
    },
    {
      id: 'l1',
      fromMonth: '2026-04',
      untilMonth: '2026-10',
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      position: 'Manager',
      fixedPay: 40000,
      inPodPay: true,
      canCloseDeals: true,
    },
  ],
  changes: [
    {
      kind: 'RosterChanged',
      fromMonth: '2026-11',
      changedAt: '2026-12-17T10:42:00Z',
      changedBy: 'Asha Admin',
      items: [{ field: 'pay', before: '40000.00', after: '45000.00' }],
    },
  ],
  warnings: [],
};

const list: Members = {
  currentMonth: '2026-12',
  canAdd: true,
  members: [],
  pods: [],
  teams: [{ id: 't1', name: 'Rentals', pods: [{ id: 'p1', name: 'Pod A' }] }],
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

  it('lists the roster history with months, position, pod and pay (AC-9)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('From Nov 2026');
    expect(text).toContain('Apr 2026 – Oct 2026');
    expect(text).toContain('ASM · Rentals · Pod A');
    expect(text).toContain('₹40,000');
    expect(text).toContain('₹45,000');
  });

  it('shows the change history with who made each change (REQ-SETUP-003b AC-3, AC-4)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Change history');
    expect(text).toContain('Change from Nov 2026');
    expect(text).toContain('Pay: ₹40,000 → ₹45,000');
    expect(text).toContain('by Asha Admin');
  });

  it('sends a change from a month with the current line as the starting point (AC-4)', async () => {
    const fixture = await render();
    clickText(fixture, 'Change pay, position or pod');
    set(fixture, '#change-from', '2027-01');
    set(fixture, '#change-line-pay', '50000');

    submit(fixture, 'Change pay, position or pod');

    const request = http.expectOne('/api/members/m1/roster');
    expect(request.request.body).toEqual({
      fromMonth: '2027-01',
      line: {
        teamId: 't1',
        podId: 'p1',
        position: 'Manager',
        fixedPay: 50000,
        inPodPay: true,
        canCloseDeals: true,
      },
    });
  });

  it('records leaving on the last day of the chosen month (AC-5)', async () => {
    const fixture = await render();
    clickText(fixture, 'Record leaving');
    set(fixture, '#left-month', '2026-11');

    expect(page(fixture).textContent).toContain('Leaves on 30 Nov 2026');
    submit(fixture, 'Record leaving');

    expect(http.expectOne('/api/members/m1/leave').request.body).toEqual({
      leftDate: '2026-11-30',
    });
  });

  it('does not offer changes to your own line (AC-2)', async () => {
    const text = page(await render({ ...rahul, isMe: true })).textContent ?? '';

    expect(text).toContain('Ask someone else to change your own pay or position.');
    expect(text).not.toContain('Change pay, position or pod');
  });

  it('shows the ₹0 warning the API sends (AC-8)', async () => {
    const warning = "Rahul adds nothing to Pod Pay, so the pod's target won't include them.";

    expect(page(await render({ ...rahul, warnings: [warning] })).textContent).toContain(warning);
  });
});
