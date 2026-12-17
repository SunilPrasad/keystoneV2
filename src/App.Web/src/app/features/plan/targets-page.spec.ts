import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Targets } from './targets.models';
import { TargetsPage } from './targets-page';

const screen: Targets = {
  currentMonth: '2026-12',
  month: '2026-12',
  editable: true,
  teams: [
    { id: 't1', name: 'Rentals' },
    { id: 't2', name: 'ISD' },
  ],
  teamId: 't1',
  team: { computed: 840000, override: null, used: 840000, canSet: true },
  settings: {
    targetMultiple: 7,
    buildingFrom: 5,
    excellentFrom: 10,
    planningNetPerDeal: 20000,
    fromMonth: null,
    canChange: true,
    upcoming: [
      {
        fromMonth: '2027-02',
        targetMultiple: 8,
        buildingFrom: 6,
        excellentFrom: 12,
        planningNetPerDeal: 25000,
      },
    ],
  },
  pods: [
    {
      podId: 'p1',
      podName: 'Pod A',
      asmName: 'Rahul',
      podPay: 70000,
      computed: 490000,
      override: null,
      used: 490000,
      zones: { buildingFrom: 350000, targetFrom: 490000, excellentFrom: 700000 },
      canSet: true,
      warnings: [],
    },
    {
      podId: 'p2',
      podName: 'Pod B',
      asmName: null,
      podPay: 0,
      computed: 0,
      override: 350000,
      used: 350000,
      zones: { buildingFrom: 250000, targetFrom: 350000, excellentFrom: 500000 },
      canSet: true,
      warnings: [],
    },
  ],
};

describe('TargetsPage (REQ-PLAN-001)', () => {
  let http: HttpTestingController;

  async function render(data: Targets = screen) {
    const fixture = TestBed.createComponent(TargetsPage);
    fixture.detectChanges();
    http.expectOne('/api/targets').flush(data);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: Awaited<ReturnType<typeof render>>) =>
    fixture.nativeElement as HTMLElement;

  function set(fixture: Awaited<ReturnType<typeof render>>, selector: string, value: string) {
    const element = page(fixture).querySelector(selector) as HTMLInputElement | HTMLSelectElement;
    element.value = value;
    element.dispatchEvent(
      new Event(element instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true }),
    );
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

  function submit(fixture: Awaited<ReturnType<typeof render>>, label: string) {
    (page(fixture).querySelector(`form[aria-label="${label}"]`) as HTMLFormElement).requestSubmit();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TargetsPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows each pod with Pod Pay, the 7× target, the override and the target used (AC-1, AC-3)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Calculated (7× Pod Pay)');
    expect(text).toContain('Pod target');
    expect(text).toContain('₹70,000');
    expect(text).toContain('₹4,90,000');
    expect(text).toContain('₹3,50,000');
    expect(text).toContain('(override)');
  });

  it('shows the team target, the settings and a planned change (AC-4, AC-6)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('₹8,40,000');
    expect(text).toContain('Target 7× Pod Pay · building from 5× · excellent from 10×');
    expect(text).toContain('The default for every team');
    expect(text).toContain('From February 2027: target 8×');
  });

  it('shows where each zone starts (AC-7)', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Building ₹2,50,000');
    expect(text).toContain('Excellent ₹5,00,000');
  });

  it('sets a pod target for the month shown (AC-3)', async () => {
    const fixture = await render();
    const buttons = [...page(fixture).querySelectorAll('button')].filter(
      (button) => button.textContent?.trim() === 'Set pod target',
    );
    buttons[0].click();
    fixture.detectChanges();
    set(fixture, '#override-amount', '500000');

    submit(fixture, 'Pod A target for December 2026');

    const request = http.expectOne('/api/targets/pods/p1/override');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ month: '2026-12', amount: 500000 });
  });

  it('clears an override (AC-3)', async () => {
    const fixture = await render();
    const buttons = [...page(fixture).querySelectorAll('button')].filter(
      (button) => button.textContent?.trim() === 'Set pod target',
    );
    buttons[1].click();
    fixture.detectChanges();

    clickText(fixture, 'Clear override');

    expect(http.expectOne('/api/targets/pods/p2/override').request.body).toEqual({
      month: '2026-12',
      amount: null,
    });
  });

  it('changes the target settings from the month shown (AC-6)', async () => {
    const fixture = await render({ ...screen, month: '2027-01' });
    clickText(fixture, 'Change target settings');
    expect(page(fixture).textContent).toContain('They apply from January 2027 onward');
    set(fixture, '#settings-multiple', '8');
    set(fixture, '#settings-planning-net', '25,000');

    submit(fixture, 'Change target settings');

    expect(http.expectOne('/api/targets/teams/t1/settings').request.body).toEqual({
      fromMonth: '2027-01',
      targetMultiple: 8,
      buildingFrom: 5,
      excellentFrom: 10,
      planningNetPerDeal: 25000,
    });
  });

  it('asks for a planning net per deal above ₹0 (REQ-HOME-001 AC-5)', async () => {
    const fixture = await render();
    clickText(fixture, 'Change target settings');
    expect(page(fixture).textContent).toContain('Planning net per deal');
    set(fixture, '#settings-planning-net', '0');

    submit(fixture, 'Change target settings');
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain('Enter the planning net per deal in rupees');
  });

  it('explains a rupee amount entered as a multiple, without saving (AC-6)', async () => {
    const fixture = await render();
    clickText(fixture, 'Change target settings');
    set(fixture, '#settings-multiple', '840000');

    submit(fixture, 'Change target settings');
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain('not a rupee amount');
  });

  it('explains values that do not rise, without saving (AC-6)', async () => {
    const fixture = await render();
    clickText(fixture, 'Change target settings');
    set(fixture, '#settings-multiple', '12');

    submit(fixture, 'Change target settings');
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain('the target below excellent from (10×)');
  });

  it('loads another team or month when chosen', async () => {
    const fixture = await render();

    set(fixture, '#target-month', '2027-01');

    const request = http.expectOne(
      (req) => req.url === '/api/targets' && req.params.get('month') === '2027-01',
    );
    expect(request.request.params.get('teamId')).toBe('t1');
  });

  it('shows a past month as fixed, with nothing to change (AC-5)', async () => {
    const past: Targets = {
      ...screen,
      month: '2026-11',
      editable: false,
      team: { ...screen.team!, canSet: false },
      pods: screen.pods.map((pod) => ({ ...pod, canSet: false })),
    };
    const text = page(await render(past)).textContent ?? '';

    expect(text).toContain('November 2026 has passed, so its targets are fixed.');
    expect(text).not.toContain('Set pod target');
    expect(text).not.toContain('Set team target');
    expect(text).not.toContain('Change target settings');
  });

  it('hides Pod Pay and the team target from an ASM (AC-10)', async () => {
    const asmView: Targets = {
      ...screen,
      team: null,
      settings: { ...screen.settings!, canChange: false },
      pods: [{ ...screen.pods[1], podPay: null, canSet: false }],
    };
    const text = page(await render(asmView)).textContent ?? '';

    expect(text).not.toContain('Team target');
    expect(text).not.toContain('Pod Pay ₹');
    expect(text).not.toContain('Change target settings');
  });

  it('shows the ₹0 Pod Pay warning the API sends (AC-11)', async () => {
    const warning =
      'Pod B has no Pod Pay in Jan-2027, so its target is ₹0. Set an override or check the roster.';
    const data: Targets = {
      ...screen,
      pods: [{ ...screen.pods[1], override: null, used: 0, warnings: [warning] }],
    };

    expect(page(await render(data)).textContent).toContain(warning);
  });
});
