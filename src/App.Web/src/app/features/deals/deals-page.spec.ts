import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Deal, Deals } from './deals.models';
import { DealsPage } from './deals-page';

const deal: Deal = {
  id: 'd1',
  dealDate: '2026-12-10',
  property: 'Flat 4B, Palm Court',
  renter: 'R. Shah',
  type: 'Intake',
  typeLabel: 'Intake',
  gross: 50000,
  sharePercent: 50,
  net: 25000,
  closedByMemberId: 'm-priya',
  closedByName: 'Priya',
  podId: 'p1',
  podName: 'Pod A',
  coordinatorMemberId: null,
  coordinatorName: null,
  canChange: true,
};

const screen: Deals = {
  currentMonth: '2026-12',
  month: '2026-12',
  editable: true,
  teams: [{ id: 't1', name: 'Rentals' }],
  teamId: 't1',
  totals: { netBrokerage: 25000, dealsRented: 1, averageNet: 25000 },
  pods: [
    { podId: 'p1', podName: 'Pod A', netBrokerage: 25000, dealsRented: 1, target: 490000 },
    { podId: 'p2', podName: 'Pod B', netBrokerage: 0, dealsRented: 0, target: 210000 },
  ],
  deals: [deal],
  form: {
    firstDay: '2026-12-01',
    today: '2026-12-15',
    types: [
      { type: 'DirectPortfolio', label: 'Direct-Portfolio', defaultSharePercent: 100 },
      { type: 'Intake', label: 'Intake', defaultSharePercent: 50 },
      { type: 'Service', label: 'Service', defaultSharePercent: 0 },
    ],
    closers: [
      { memberId: 'm-priya', name: 'Priya', podName: 'Pod A', designation: null },
      { memberId: 'm-vikram', name: 'Vikram', podName: 'Pod B', designation: null },
    ],
    coordinators: [
      { memberId: 'm-sana', name: 'Sana', podName: 'Pod A', designation: 'Sales Coordinator' },
    ],
  },
};

describe('DealsPage (REQ-DEAL-001)', () => {
  let http: HttpTestingController;

  async function render(data: Deals = screen) {
    const fixture = TestBed.createComponent(DealsPage);
    fixture.detectChanges();
    http.expectOne('/api/deals').flush(data);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  type Fixture = Awaited<ReturnType<typeof render>>;
  const page = (fixture: Fixture) => fixture.nativeElement as HTMLElement;

  function set(fixture: Fixture, selector: string, value: string) {
    const element = page(fixture).querySelector(selector) as HTMLInputElement | HTMLSelectElement;
    element.value = value;
    element.dispatchEvent(
      new Event(element instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true }),
    );
    fixture.detectChanges();
  }

  function click(fixture: Fixture, label: string) {
    const button = [...page(fixture).querySelectorAll('button')].find(
      (element) =>
        element.textContent?.trim() === label || element.getAttribute('aria-label') === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  function submit(fixture: Fixture, label: string) {
    (page(fixture).querySelector(`form[aria-label="${label}"]`) as HTMLFormElement).requestSubmit();
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [DealsPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the tiles, each pod against its target and the deals (AC-5)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Net brokerage');
    expect(text).toContain('Deals rented');
    expect(text).toContain('Average net per deal');
    expect(text).toContain('₹25,000');
    expect(text).toContain('of ₹4,90,000 pod target');
    expect(text).toContain('Flat 4B, Palm Court');
    expect(text).toContain('Priya');
  });

  it('logs a deal, with the share filled in from the type (AC-1, AC-3)', async () => {
    const fixture = await render();
    click(fixture, 'Log deal');
    set(fixture, '#deal-property', 'Flat 7, Lake View');
    set(fixture, '#deal-type', 'DirectPortfolio');
    set(fixture, '#deal-gross', '20000');
    set(fixture, '#deal-closed-by', 'm-vikram');

    expect((page(fixture).querySelector('#deal-share') as HTMLInputElement).value).toBe('100');
    submit(fixture, 'Log a deal');

    const request = http.expectOne('/api/deals');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      dealDate: '2026-12-15',
      property: 'Flat 7, Lake View',
      renter: null,
      type: 'DirectPortfolio',
      gross: 20000,
      sharePercent: 100,
      closedByMemberId: 'm-vikram',
      coordinatorMemberId: null,
    });
  });

  it('a Service deal has no brokerage (AC-3)', async () => {
    const fixture = await render();
    click(fixture, 'Log deal');
    set(fixture, '#deal-type', 'Service');

    expect((page(fixture).querySelector('#deal-gross') as HTMLInputElement).value).toBe('0');
    expect((page(fixture).querySelector('#deal-share') as HTMLInputElement).value).toBe('0');
  });

  it('asks whose deal it is before saving (AC-2)', async () => {
    const fixture = await render();
    click(fixture, 'Log deal');
    set(fixture, '#deal-type', 'Intake');
    set(fixture, '#deal-gross', '1000');

    submit(fixture, 'Log a deal');

    expect(page(fixture).textContent).toContain('Choose whose deal this is.');
  });

  it('changes a deal from the pencil button (AC-6)', async () => {
    const fixture = await render();
    click(fixture, 'Change deal for Flat 4B, Palm Court');
    set(fixture, '#deal-gross', '60000');

    submit(fixture, 'Change deal');

    const request = http.expectOne('/api/deals/d1');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toMatchObject({ gross: 60000, sharePercent: 50, type: 'Intake' });
  });

  it('removes a deal after confirming (AC-6)', async () => {
    const fixture = await render();
    click(fixture, 'Remove deal for Flat 4B, Palm Court');
    await fixture.whenStable();
    fixture.detectChanges();

    const confirm = [...document.querySelectorAll('button')].find(
      (button) => button.textContent?.trim() === 'Remove deal',
    );
    confirm!.click();

    expect(http.expectOne('/api/deals/d1').request.method).toBe('DELETE');
  });

  it('shows a past month as fixed, with no way to log or change (AC-4)', async () => {
    const past: Deals = {
      ...screen,
      month: '2026-11',
      editable: false,
      form: null,
      deals: [{ ...deal, canChange: false }],
    };
    const fixture = await render(past);
    const text = page(fixture).textContent ?? '';

    expect(text).toContain('November 2026 has passed, so its deals are fixed.');
    expect(text).not.toContain('Log deal');
    expect(page(fixture).querySelector('[aria-label^="Change deal"]')).toBeNull();
  });

  it('loads another month when chosen', async () => {
    const fixture = await render();

    set(fixture, '#deal-month', '2026-11');

    const request = http.expectOne(
      (req) => req.url === '/api/deals' && req.params.get('month') === '2026-11',
    );
    expect(request.request.params.get('teamId')).toBe('t1');
  });
});
