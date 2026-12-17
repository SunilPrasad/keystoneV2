import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { Session } from '../../core/session';
import { Roles } from './roles.models';
import { RolesPage } from './roles-page';

const people = [
  { memberId: 'me', name: 'Asha Admin' },
  { memberId: 'm1', name: 'Priya' },
  { memberId: 'm2', name: 'Rahul' },
];

const screen: Roles = {
  roles: [
    { id: 'admin', name: 'Admin', isAdmin: true, accesses: [], people: [people[0]] },
    {
      id: 'r1',
      name: 'Pod Manager',
      isAdmin: false,
      accesses: [
        { code: 'deals.view', scope: 'Pod' },
        { code: 'settings.manage', scope: 'Company' },
      ],
      people: [people[2]],
    },
  ],
  accesses: [
    {
      code: 'deals.view',
      name: 'View deals',
      area: 'Deals',
      isSensitive: false,
      isCompanyOnly: false,
    },
    {
      code: 'salaries.view',
      name: 'View salaries',
      area: 'People',
      isSensitive: true,
      isCompanyOnly: false,
    },
    {
      code: 'settings.manage',
      name: 'Company settings',
      area: 'Company',
      isSensitive: false,
      isCompanyOnly: true,
    },
  ],
  people,
};

describe('RolesPage (REQ-SETUP-004)', () => {
  let http: HttpTestingController;

  async function render(roles: Roles = screen) {
    const signingIn = TestBed.inject(Session).load();
    http.expectOne('/api/auth/me').flush({
      memberId: 'me',
      name: 'Asha Admin',
      email: null,
      permissions: { 'roles.manage': 'Company' },
    });
    await signingIn;
    const fixture = TestBed.createComponent(RolesPage);
    fixture.detectChanges();
    http.expectOne('/api/roles').flush(roles);
    await settle(fixture);
    return fixture;
  }

  type Fixture = Awaited<ReturnType<typeof render>>;

  const page = (fixture: Fixture) => fixture.nativeElement as HTMLElement;
  const card = (fixture: Fixture, name: string) =>
    page(fixture).querySelector(`section[aria-label="${name}"]`) as HTMLElement;

  async function settle(fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) {
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function click(fixture: Fixture, label: string, within: HTMLElement = page(fixture)) {
    const button = [...within.querySelectorAll('button')].find(
      (element) =>
        element.getAttribute('aria-label') === label || element.textContent?.trim() === label,
    );
    if (!button) throw new Error(`No button "${label}"`);
    button.click();
    fixture.detectChanges();
  }

  function setValue(element: HTMLInputElement | HTMLSelectElement, value: string) {
    element.value = value;
    element.dispatchEvent(new Event(element instanceof HTMLSelectElement ? 'change' : 'input'));
  }

  function tick(fixture: Fixture, name: string, within: HTMLElement) {
    const label = [...within.querySelectorAll('label')].find((element) =>
      element.textContent?.includes(name),
    );
    const box = label?.querySelector('input') as HTMLInputElement;
    box.click();
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [RolesPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists each role with its accesses and people; the Admin role is built in (AC-5)', async () => {
    const fixture = await render();
    const admin = card(fixture, 'Admin').textContent ?? '';
    const podManager = card(fixture, 'Pod Manager').textContent ?? '';

    expect(page(fixture).querySelector('h1 + p')?.textContent).toContain(
      "for example a Pod Manager who sees and closes their pod's deals",
    );
    expect(admin).toContain('Built in');
    expect(admin).toContain('Every access, for the whole company');
    expect(card(fixture, 'Admin').querySelector('[aria-label="Delete Admin"]')).toBeNull();
    expect(podManager).toContain('View deals · Pod');
    expect(podManager).toContain('Company settings');
    expect(podManager).toContain('Rahul');
  });

  it('adds a role with no accesses yet', async () => {
    const fixture = await render();
    setValue(page(fixture).querySelector('#new-role') as HTMLInputElement, 'Team Head');
    click(fixture, 'Add role');

    const request = http.expectOne('/api/roles');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ name: 'Team Head', accesses: [] });
    request.flush(screen);
  });

  it('adds a suggested sales role with one click, with no accesses yet', async () => {
    const fixture = await render();
    const suggestions = page(fixture).querySelector('section[aria-label="Common sales roles"]');

    expect(suggestions?.querySelector('[aria-label="Add Pod Manager"]')).toBeNull();
    click(fixture, 'Add Team Leader', suggestions as HTMLElement);

    const request = http.expectOne('/api/roles');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ name: 'Team Leader', accesses: [] });
    request.flush(screen);
  });

  it('changes accesses with a scope, warning when salaries can be seen (AC-3, AC-11)', async () => {
    const fixture = await render();
    const podManager = card(fixture, 'Pod Manager');
    click(fixture, 'Change accesses', podManager);

    tick(fixture, 'View salaries', podManager);
    expect(podManager.textContent).toContain('This lets people see salaries.');
    const scope = podManager.querySelector('#role-r1-salaries\\.view') as HTMLSelectElement;
    setValue(scope, 'Team');
    click(fixture, 'Save accesses', podManager);

    const request = http.expectOne('/api/roles/r1');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Pod Manager',
      accesses: [
        { code: 'deals.view', scope: 'Pod' },
        { code: 'salaries.view', scope: 'Team' },
        { code: 'settings.manage', scope: null },
      ],
    });
    request.flush(screen);
  });

  it('gives and takes a role, never offering your own (AC-6)', async () => {
    const fixture = await render();
    const podManager = card(fixture, 'Pod Manager');
    const select = podManager.querySelector('#role-person-r1') as HTMLSelectElement;
    const options = [...select.options].map((option) => option.textContent?.trim());

    expect(options).toEqual(['Choose a person', 'Priya']);
    setValue(select, 'm1');
    click(fixture, 'Give role', podManager);
    http.expectOne({ method: 'PUT', url: '/api/roles/r1/people/m1' }).flush(screen);
    await settle(fixture);

    click(fixture, 'Take Pod Manager from Rahul', card(fixture, 'Pod Manager'));
    http.expectOne({ method: 'DELETE', url: '/api/roles/r1/people/m2' }).flush(screen);
    expect(card(fixture, 'Admin').textContent).toContain("You can't change your own roles");
  });

  it('confirms before deleting, saying who loses the role (AC-7)', async () => {
    const fixture = await render();
    click(fixture, 'Delete Pod Manager', card(fixture, 'Pod Manager'));
    await settle(fixture);

    const dialog = document.body.textContent ?? '';
    expect(dialog).toContain('Delete Pod Manager?');
    expect(dialog).toContain('1 person has this role. They will lose its access.');
    const confirm = [...document.body.querySelectorAll('button')].find(
      (button) => button.textContent?.trim() === 'Delete role',
    ) as HTMLButtonElement;
    confirm.click();
    http.expectOne({ method: 'DELETE', url: '/api/roles/r1' }).flush(screen);
  });

  it("shows the API's words when a change is refused", async () => {
    const fixture = await render();
    setValue(page(fixture).querySelector('#new-role') as HTMLInputElement, 'pod manager');
    click(fixture, 'Add role');
    http
      .expectOne('/api/roles')
      .flush(
        { detail: 'There is already a role called pod manager.' },
        { status: 409, statusText: 'Conflict' },
      );
    await settle(fixture);

    expect(page(fixture).textContent).toContain('There is already a role called pod manager.');
  });
});
