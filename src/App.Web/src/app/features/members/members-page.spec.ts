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
      position: 'Manager',
      fixedPay: 45000,
      inPodPay: true,
      canCloseDeals: true,
      weeklyOffDay: 'Sunday',
      status: 'Leaving',
      isMe: false,
      canManage: true,
    },
  ],
  pods: [
    {
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p1',
      podName: 'Pod A',
      asmName: 'Rahul',
      podPay: 70000,
      warnings: [],
    },
    {
      teamId: 't1',
      teamName: 'Rentals',
      podId: 'p2',
      podName: 'Pod B',
      asmName: null,
      podPay: 0,
      warnings: ['Pod B has no ASM in Dec-2026.'],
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

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MembersPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists members with their pod, position and pay, and each pod with its Pod Pay (AC-7)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Rahul');
    expect(text).toContain('Rentals · Pod A');
    expect(text).toContain('ASM');
    expect(text).toContain('₹45,000');
    expect(text).toContain('₹70,000');
  });

  it('shows roster details and status for each member (REQ-SETUP-003b AC-1, AC-2)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('In Pod Pay');
    expect(text).toContain('Can close deals');
    expect(text).toContain('Sunday');
    expect(text).toContain('1 Apr 2026');
    expect(text).toContain('Leaving');
    expect(text).not.toContain('rahul@example.com');
  });

  it('shows the warning for a pod with no ASM (AC-6)', async () => {
    expect(page(await render()).textContent).toContain('Pod B has no ASM in Dec-2026.');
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

  it('adds a member from their joining month with the ticks pre-filled by position (AC-3)', async () => {
    const fixture = await render();
    clickText(fixture, 'Add member');
    set(fixture, '#member-name', 'Priya');
    set(fixture, '#member-email', 'priya@example.com');
    set(fixture, '#member-joined', '2026-11');
    set(fixture, '#new-line-team', 't1');
    set(fixture, '#new-line-pod', 'p1');
    set(fixture, '#new-line-position', 'SalesCoordinator');
    set(fixture, '#new-line-pay', '18000');

    (
      page(fixture).querySelector('form[aria-label="Add member"]') as HTMLFormElement
    ).requestSubmit();

    const request = http.expectOne('/api/members');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      name: 'Priya',
      email: 'priya@example.com',
      joinedDate: '2026-11-01',
      firstLine: {
        teamId: 't1',
        podId: 'p1',
        position: 'SalesCoordinator',
        fixedPay: 18000,
        inPodPay: false,
        canCloseDeals: false,
      },
    });
  });
});
