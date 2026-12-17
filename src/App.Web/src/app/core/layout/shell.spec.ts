import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { PermissionScope, Session } from '../session';
import { Shell } from './shell';

describe('Shell', () => {
  let http: HttpTestingController;

  async function render(permissions: Record<string, PermissionScope>) {
    const signingIn = TestBed.inject(Session).load();
    http.expectOne('/api/auth/me').flush({ memberId: 'm1', name: 'Sam', email: null, permissions });
    await signingIn;
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    http
      .expectOne('/api/company/summary')
      .flush({ name: 'Lisa Home', financialYear: 'FY 2026-27' });
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Shell],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('tells someone with no role to ask their Admin (REQ-SETUP-004 AC-8)', async () => {
    const element = await render({});

    expect(element.textContent).toContain("You don't have any access yet");
    expect(element.textContent).toContain('Ask your Admin to give you a role.');
    expect(element.querySelector('router-outlet')).toBeNull();
  });

  it('shows only the pages the accesses allow (REQ-SETUP-004 AC-13)', async () => {
    const links = [
      ...(await render({ 'deals.view': 'Own', 'home.view': 'Own' })).querySelectorAll('aside a'),
    ].map((link) => link.textContent?.trim());

    expect(links).toEqual(['Home', 'Deals']);
  });

  it('shows Roles and Designations to Admins', async () => {
    const element = await render({
      'roles.manage': 'Company',
      'designations.manage': 'Company',
      'home.view': 'Company',
    });

    expect(element.querySelector('a[href="/team-setup/roles"]')).not.toBeNull();
    expect(element.querySelector('a[href="/team-setup/designations"]')).not.toBeNull();
  });

  it('lists Team setup as Company, Designations, Roles, Teams, Members', async () => {
    const element = await render({
      'settings.manage': 'Company',
      'designations.manage': 'Company',
      'roles.manage': 'Company',
      'organisation.manage': 'Company',
      'members.view': 'Company',
    });

    const links = [...element.querySelectorAll('aside a')].map((link) => link.textContent?.trim());
    expect(links).toEqual(['Company', 'Designations', 'Roles', 'Teams', 'Members']);
  });
});
