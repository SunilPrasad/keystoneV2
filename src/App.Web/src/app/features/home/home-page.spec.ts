import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { Session } from '../../core/session';
import { BrokerageMonth, Home } from './home.models';
import { HomePage } from './home-page';

function month(
  key: string,
  target: number,
  net: number | null,
  extra: Partial<BrokerageMonth> = {},
): BrokerageMonth {
  return {
    month: key,
    podPay: target / 7,
    target,
    threshold: (target * 5) / 7,
    excellent: (target * 10) / 7,
    net,
    variance: net === null ? null : net - target,
    percent: net === null || target === 0 ? null : Math.round((net * 100) / target),
    rented: net === null ? null : 1,
    zone: null,
    cumulativeTarget: target,
    cumulativeThreshold: (target * 5) / 7,
    cumulativeExcellent: (target * 10) / 7,
    cumulativeNet: net,
    ...extra,
  };
}

/** The API test's December: ₹1,43,000 done of ₹7,00,000, Tuesday off, day 12 of 26. */
const home: Home = {
  currentMonth: '2026-12',
  month: '2026-12',
  months: ['2026-12', '2026-11'],
  teams: [{ id: 't1', name: 'Rentals' }],
  teamId: 't1',
  brokerage: {
    financialYear: 'FY 2026-27',
    tillDate: {
      monthTarget: 700000,
      workingDaysDone: 12,
      workingDaysInMonth: 26,
      weeklyOff: 'Tuesday',
      paceTarget: 323076.92,
      mtdDone: 143000,
      mtdPercentOfPace: 44,
      mtdPending: -180076.92,
      ytdTarget: 323076.92,
      closedFrom: '2026-04',
      closedThrough: '2026-11',
      ytdDone: 335000,
      ytdPercent: 104,
      ytdPending: 11923.08,
    },
    tiles: {
      monthNet: 143000,
      monthPercentOfTarget: 20,
      zone: 'Poor',
      stillNeeded: 557000,
      dealsNeeded: 28,
      planningNetPerDeal: 20000,
      workingDaysLeft: 14,
      closedNet: 192000,
      closedTarget: 0,
      closedVariance: 192000,
      yearTarget: 2800000,
      monthsLeft: 4,
      requiredRunRate: 652000,
      currentRunRate: 64000,
      requiredAboveCurrent: true,
      landing: 448000,
    },
    months: [
      month('2026-11', 0, 62000, { cumulativeNet: 192000 }),
      month('2026-12', 700000, 143000, { zone: 'Poor', rented: 4, cumulativeNet: 335000 }),
      month('2027-01', 700000, null),
    ],
    total: {
      podPay: 400000,
      target: 2800000,
      net: 335000,
      variance: -2465000,
      percent: 12,
      rented: 7,
    },
    dealMix: {
      types: [
        { type: 'Intake', label: 'Intake', deals: 1, net: 25000, averageNet: 25000 },
        { type: 'Release', label: 'Release', deals: 1, net: 18000, averageNet: 18000 },
      ],
      all: { type: null, label: 'All', deals: 2, net: 43000, averageNet: 21500 },
      releaseDeals: 1,
      releaseMarginGivenAway: 18000,
    },
  },
};

describe('HomePage (REQ-HOME-001)', () => {
  let http: HttpTestingController;
  let granted: string[];

  async function render(data: Home = home) {
    const fixture = TestBed.createComponent(HomePage);
    fixture.detectChanges();
    if (granted.includes('members.view')) {
      http.expectOne('/api/home').flush(data);
    }
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  type Fixture = Awaited<ReturnType<typeof render>>;
  const text = (fixture: Fixture) => (fixture.nativeElement as HTMLElement).textContent ?? '';

  beforeEach(() => {
    granted = ['members.view'];
    TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: Session,
          useValue: { can: (permission: string) => granted.includes(permission), me: () => null },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the till-date card against the pace target (section 1, AC-4)', async () => {
    const page = text(await render());

    expect(page).toContain('MTD target (pace)');
    expect(page).toContain('₹3.23L');
    expect(page).toContain('₹7L for the month · expected by working day 12 of 26 (Tuesday off)');
    expect(page).toContain('44% of the pace target');
    expect(page).toContain('−₹1.8L');
    expect(page).toContain('₹1.8L deal-done brokerage behind the pace');
    expect(page).toContain('deal-done brokerage, Apr-26 – Nov-26 in full + Dec-26 to date');
    expect(page).toContain('104% of the YTD target');
  });

  it('shows the tiles with the planning names (section 2, AC-5, AC-6)', async () => {
    const page = text(await render());

    expect(page).toContain('Dec-26 deal-done brokerage');
    expect(page).toContain('vs target ₹7L · 20%');
    expect(page).toContain('Pod zone');
    expect(page).toContain('Poor');
    expect(page).toContain('≈ 28 deals at ₹20k · 14 working days left');
    expect(page).toContain('₹1.92L of ₹0 through Nov-26');
    expect(page).toContain('₹6.52L/mo');
    expect(page).toContain(
      'for 4 months to reach FY ₹28L · current ₹64k/mo (avg of last 3 reported)',
    );
    expect(page).toContain('FY landing at current run-rate');
    expect(page).toContain('₹4.48L');
  });

  it('shows both charts, the gap and the month table with its FY total (sections 3–5)', async () => {
    const fixture = await render();
    const page = text(fixture);

    expect(page).toContain('Month by month — brokerage vs target');
    expect(page).toContain('Cumulative — brokerage vs target');
    expect(page).toContain('FY target ₹28L · gap at Nov-26: +₹1.92L');
    expect(page).toContain('Pod Pay');
    expect(page).toContain('FY 2026-27 total');
    expect(page).toContain('₹28,00,000');
  });

  it('hides Pod Pay from viewers who may not see pay (AC-8)', async () => {
    const withoutPay: Home = {
      ...home,
      brokerage: {
        ...home.brokerage!,
        months: home.brokerage!.months.map((row) => ({ ...row, podPay: null })),
        total: { ...home.brokerage!.total, podPay: null },
      },
    };

    const fixture = await render(withoutPay);
    const headers = [...(fixture.nativeElement as HTMLElement).querySelectorAll('th')].map((th) =>
      th.textContent?.trim(),
    );

    expect(headers).toContain('Target');
    expect(headers).not.toContain('Pod Pay');
  });

  it('shows the deal mix and the Release margin (section 6)', async () => {
    const page = text(await render());

    expect(page).toContain('Deal mix · December 2026');
    expect(page).toContain('₹21,500');
    expect(page).toContain(
      'Release deals this month: 1 · margin given away ≈ ₹18k (the other half)',
    );
  });

  it('loads another reporting month when chosen', async () => {
    const fixture = await render();
    const select = (fixture.nativeElement as HTMLElement).querySelector(
      '#home-month',
    ) as HTMLSelectElement;

    select.value = '2026-11';
    select.dispatchEvent(new Event('change', { bubbles: true }));

    const request = http.expectOne(
      (req) => req.url === '/api/home' && req.params.get('month') === '2026-11',
    );
    expect(request.request.params.get('teamId')).toBe('t1');
  });

  it('shows the welcome card to members who cannot see a team (AC-8)', async () => {
    granted = [];

    const page = text(await render());

    expect(page).toContain("Your team's brokerage shows here once you can see a whole team.");
  });
});
