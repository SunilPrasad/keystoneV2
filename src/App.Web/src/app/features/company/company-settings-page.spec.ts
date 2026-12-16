import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CompanySettings } from './company.models';
import { CompanySettingsPage } from './company-settings-page';

const settings: CompanySettings = {
  name: 'Lisa Home Solutions',
  timeZone: 'Asia/Kolkata',
  financialYearStartMonth: 4,
  financialYearLocked: false,
  currentFinancialYear: 'FY 2026-27',
  currentMonth: '2026-12',
  weeklyOffDay: 'Tuesday',
  upcomingWeeklyOffChanges: [{ fromMonth: '2027-01', day: 'Sunday' }],
};

describe('CompanySettingsPage (REQ-SETUP-001)', () => {
  let http: HttpTestingController;

  async function render(current: CompanySettings = settings) {
    const fixture = TestBed.createComponent(CompanySettingsPage);
    fixture.detectChanges();
    http.expectOne('/api/company/settings').flush(current);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  function submit(fixture: Awaited<ReturnType<typeof render>>) {
    (fixture.nativeElement.querySelector('form') as HTMLFormElement).dispatchEvent(
      new Event('submit'),
    );
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [CompanySettingsPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows the current financial year and the upcoming weekly off change', async () => {
    const page: HTMLElement = (await render()).nativeElement;

    expect(page.textContent).toContain('Current: FY 2026-27');
    expect(page.textContent).toContain('From January 2027: Sunday');
  });

  it('shows the saved choices in the drop-downs and sends them back as the API expects', async () => {
    const fixture = await render({ ...settings, weeklyOffDay: null });
    const page: HTMLElement = fixture.nativeElement;
    const select = (id: string) => page.querySelector(`#${id}`) as HTMLSelectElement;

    expect(select('timeZone').value).toBe('Asia/Kolkata');
    expect(select('fyStart').value).toBe('4');
    expect(select('weeklyOff').value).toBe('');
    expect(select('fromMonth').value).toBe('2026-12');

    select('weeklyOff').value = 'Sunday';
    select('weeklyOff').dispatchEvent(new Event('change'));
    select('fromMonth').value = '2027-01';
    select('fromMonth').dispatchEvent(new Event('change'));
    submit(fixture);

    const put = http.expectOne('/api/company/settings');
    expect(put.request.body).toEqual({
      name: 'Lisa Home Solutions',
      timeZone: 'Asia/Kolkata',
      financialYearStartMonth: 4,
      weeklyOffDay: 'Sunday',
      weeklyOffFromMonth: '2027-01',
    });
    put.flush(settings);
    await fixture.whenStable();
  });

  it('shows the financial-year start read-only once it is locked (AC-4)', async () => {
    const page: HTMLElement = (await render({ ...settings, financialYearLocked: true }))
      .nativeElement;

    expect(page.textContent).toContain(
      "The financial year can't be changed after targets or deals are recorded.",
    );
    expect((page.querySelector('#fyStart') as HTMLSelectElement).disabled).toBe(true);
  });

  it('sends the trimmed name and shows a blank name as an error without calling the API (AC-2)', async () => {
    const fixture = await render();
    const name = fixture.nativeElement.querySelector('#name') as HTMLInputElement;

    name.value = '   ';
    name.dispatchEvent(new Event('input'));
    submit(fixture);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Enter the company name.');

    name.value = '  LHS  ';
    name.dispatchEvent(new Event('input'));
    submit(fixture);
    const put = http.expectOne('/api/company/settings');
    expect(put.request.method).toBe('PUT');
    expect(put.request.body.name).toBe('LHS');
    put.flush({ ...settings, name: 'LHS' });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Company settings saved.');
  });

  it("shows the API's own message when a save is refused", async () => {
    const fixture = await render();

    submit(fixture);
    http
      .expectOne('/api/company/settings')
      .flush(
        { detail: "The financial year can't be changed after targets or deals are recorded." },
        { status: 409, statusText: 'Conflict' },
      );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="alert"]')?.textContent).toContain(
      "The financial year can't be changed after targets or deals are recorded.",
    );
  });
});
