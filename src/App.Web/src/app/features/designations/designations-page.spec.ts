import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { Designations } from './designations.models';
import { DesignationsPage } from './designations-page';

const list: Designations = {
  designations: [
    { id: 'd1', name: 'Sales Coordinator', people: 0 },
    { id: 'd2', name: 'Sales Executive', people: 4 },
  ],
};

describe('DesignationsPage (REQ-SETUP-008)', () => {
  let http: HttpTestingController;

  async function render(data: Designations = list) {
    const fixture = TestBed.createComponent(DesignationsPage);
    fixture.detectChanges();
    http.expectOne('/api/designations').flush(data);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  type Fixture = Awaited<ReturnType<typeof render>>;
  const page = (fixture: Fixture) => fixture.nativeElement as HTMLElement;

  function click(fixture: Fixture, label: string) {
    const button = [...document.body.querySelectorAll('button')].find(
      (element) =>
        element.getAttribute('aria-label') === label || element.textContent?.trim() === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  function type(fixture: Fixture, selector: string, value: string) {
    const input = page(fixture).querySelector(selector) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function submit(fixture: Fixture, selector: string) {
    (page(fixture).querySelector(selector)?.closest('form') as HTMLFormElement).requestSubmit();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [DesignationsPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists the designations with how many people have each', async () => {
    const text = page(await render()).textContent ?? '';

    expect(text).toContain('Sales Coordinator');
    expect(text).toContain('Nobody yet');
    expect(text).toContain('4 people');
  });

  it('starts empty for a new company (AC-2)', async () => {
    expect(page(await render({ designations: [] })).textContent).toContain('No designations yet');
  });

  it('adds a designation and shows a clash in the API words (AC-2)', async () => {
    const fixture = await render();
    type(fixture, '#new-designation', 'Team Head');
    submit(fixture, '#new-designation');
    const add = http.expectOne('/api/designations');
    expect(add.request.method).toBe('POST');
    expect(add.request.body).toEqual({ name: 'Team Head' });
    add.flush(list);
    await fixture.whenStable();

    type(fixture, '#new-designation', 'sales executive');
    submit(fixture, '#new-designation');
    http
      .expectOne('/api/designations')
      .flush(
        { detail: 'There is already a designation called sales executive.' },
        { status: 409, statusText: 'Conflict' },
      );
    await fixture.whenStable();
    fixture.detectChanges();

    expect(page(fixture).textContent).toContain(
      'There is already a designation called sales executive.',
    );
  });

  it('adds a suggested sales designation with one click, offering only ones not there yet', async () => {
    const fixture = await render();
    const suggestions = page(fixture).querySelector(
      'section[aria-label="Common sales designations"]',
    );

    expect(suggestions?.textContent).toContain('Team Leader');
    expect(suggestions?.querySelector('[aria-label="Add Sales Executive"]')).toBeNull();
    click(fixture, 'Add Team Leader');

    const request = http.expectOne('/api/designations');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ name: 'Team Leader' });
    request.flush(list);
  });

  it('renames a designation', async () => {
    const fixture = await render();
    click(fixture, 'Rename Sales Executive');
    type(fixture, '#designation-d2', 'SE');
    submit(fixture, '#designation-d2');

    const request = http.expectOne('/api/designations/d2');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ name: 'SE' });
    request.flush(list);
  });

  it('confirms before deleting, naming how many people lose it (AC-4)', async () => {
    const fixture = await render();
    click(fixture, 'Delete Sales Executive');
    await fixture.whenStable();

    expect(document.body.textContent).toContain('Delete Sales Executive?');
    expect(document.body.textContent).toContain(
      '4 people have this designation. They will be left without one.',
    );
    click(fixture, 'Delete designation');
    http.expectOne({ method: 'DELETE', url: '/api/designations/d2' }).flush(list);
  });
});
