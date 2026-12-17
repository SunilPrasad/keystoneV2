import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { Teams } from './teams.models';
import { TeamsPage } from './teams-page';

const rentals: Teams = {
  currentMonth: '2026-12',
  companyWeeklyOffDay: 'Tuesday',
  teams: [
    {
      id: 't1',
      name: 'Rentals',
      weeklyOffChoice: 'CompanyDefault',
      weeklyOffDay: 'Tuesday',
      upcomingWeeklyOffChanges: [{ fromMonth: '2027-01', choice: 'Day', day: 'Sunday' }],
      pods: [
        {
          id: 'p1',
          name: 'Pod A',
          members: [{ id: 'm1', name: 'Rahul', designation: 'Pod Manager' }],
        },
        { id: 'p2', name: 'Pod B', members: [] },
      ],
    },
  ],
};

describe('TeamsPage (REQ-SETUP-002)', () => {
  let http: HttpTestingController;

  async function render(screen: Teams = rentals) {
    const fixture = TestBed.createComponent(TeamsPage);
    fixture.detectChanges();
    http.expectOne('/api/teams').flush(screen);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const page = (fixture: Awaited<ReturnType<typeof render>>) =>
    fixture.nativeElement as HTMLElement;

  function click(fixture: Awaited<ReturnType<typeof render>>, label: string) {
    const button = [...page(fixture).querySelectorAll('button')].find(
      (element) =>
        element.getAttribute('aria-label') === label || element.textContent?.trim() === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  function type(fixture: Awaited<ReturnType<typeof render>>, selector: string, value: string) {
    const input = page(fixture).querySelector(selector) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function settle(fixture: Awaited<ReturnType<typeof render>>) {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TeamsPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists each team with its weekly off day, upcoming change and pods', async () => {
    const text = page(await render()).textContent;

    expect(text).toContain('Rentals');
    expect(text).toContain('Rahul (Pod Manager)');
    expect(text).toContain('No members yet');
    expect(text).toContain('Weekly off: Company default (Tuesday)');
    expect(text).toContain('From January 2027: Sunday');
    expect(text).toContain('Pod A');
    expect(text).toContain('Pod B');
  });

  it('shows an empty state before the first team', async () => {
    expect(page(await render({ ...rentals, teams: [] })).textContent).toContain('No teams yet');
  });

  it('adds a team and shows the screen the API returns (AC-3)', async () => {
    const fixture = await render({ ...rentals, teams: [] });
    type(fixture, '#new-team', 'Rentals');
    page(fixture).querySelector('form')!.dispatchEvent(new Event('submit'));

    const post = http.expectOne('/api/teams');
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual({ name: 'Rentals' });
    post.flush(rentals);
    await settle(fixture);

    expect(page(fixture).textContent).toContain('Pod A');
  });

  it("shows the API's message when a name is taken (AC-2)", async () => {
    const fixture = await render();
    type(fixture, '#new-team', 'rentals');
    page(fixture).querySelector('form')!.dispatchEvent(new Event('submit'));

    http
      .expectOne('/api/teams')
      .flush(
        { detail: 'A team called "rentals" already exists.' },
        { status: 409, statusText: 'Conflict' },
      );
    await settle(fixture);

    expect(page(fixture).querySelector('[role="alert"]')?.textContent).toContain(
      'A team called "rentals" already exists.',
    );
  });

  it('asks before removing a pod and shows why it cannot be removed (AC-6)', async () => {
    const fixture = await render();
    click(fixture, 'Remove Pod B');
    expect(page(fixture).textContent).toContain('Remove Pod B? Past months keep the name.');

    click(fixture, 'Remove pod');
    const request = http.expectOne('/api/teams/t1/pods/p2');
    expect(request.request.method).toBe('DELETE');
    request.flush(
      { detail: 'Move or end the roster lines of the 3 people in Pod B first.' },
      { status: 409, statusText: 'Conflict' },
    );
    await settle(fixture);

    expect(page(fixture).querySelector('[role="alert"]')?.textContent).toContain(
      'Move or end the roster lines of the 3 people in Pod B first.',
    );
  });

  it('renames a pod in place', async () => {
    const fixture = await render();
    click(fixture, 'Rename Pod A');
    type(fixture, '#pod-name-p1', 'North');
    (page(fixture).querySelector('#pod-name-p1')!.closest('form') as HTMLFormElement).dispatchEvent(
      new Event('submit'),
    );

    const put = http.expectOne('/api/teams/t1/pods/p1');
    expect(put.request.body).toEqual({ name: 'North' });
    put.flush({
      ...rentals,
      teams: [
        {
          ...rentals.teams[0],
          pods: [{ id: 'p1', name: 'North', members: [] }, rentals.teams[0].pods[1]],
        },
      ],
    });
    await settle(fixture);

    expect(page(fixture).textContent).toContain('North');
    expect(page(fixture).querySelector('#pod-name-p1')).toBeNull();
  });

  it('changes the team weekly off day from a chosen month (AC-4)', async () => {
    const fixture = await render();
    click(fixture, 'Change weekly off');
    const select = (id: string) => page(fixture).querySelector(`#${id}`) as HTMLSelectElement;
    expect(select('weekly-off-t1').value).toBe('');
    expect(select('weekly-off-from-t1').value).toBe('2026-12');

    select('weekly-off-t1').value = 'None';
    select('weekly-off-t1').dispatchEvent(new Event('change'));
    select('weekly-off-from-t1').value = '2027-02';
    select('weekly-off-from-t1').dispatchEvent(new Event('change'));
    (select('weekly-off-t1').closest('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    const put = http.expectOne('/api/teams/t1/weekly-off');
    expect(put.request.body).toEqual({ choice: 'None', day: null, fromMonth: '2027-02' });
    put.flush(rentals);
    await settle(fixture);
  });
});
