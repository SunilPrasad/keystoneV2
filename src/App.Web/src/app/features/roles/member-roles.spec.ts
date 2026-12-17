import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Roles } from './roles.models';
import { MemberRoles } from './member-roles';

const screen: Roles = {
  roles: [
    { id: 'admin', name: 'Admin', isAdmin: true, accesses: [], people: [] },
    {
      id: 'r1',
      name: 'Pod Manager',
      isAdmin: false,
      accesses: [],
      people: [{ memberId: 'm1', name: 'Priya' }],
    },
    { id: 'r2', name: 'Closer', isAdmin: false, accesses: [], people: [] },
  ],
  accesses: [],
  people: [{ memberId: 'm1', name: 'Priya' }],
};

describe('MemberRoles (REQ-SETUP-004)', () => {
  let http: HttpTestingController;

  async function render(isMe = false) {
    const fixture = TestBed.createComponent(MemberRoles);
    fixture.componentRef.setInput('memberId', 'm1');
    fixture.componentRef.setInput('name', 'Priya');
    fixture.componentRef.setInput('isMe', isMe);
    fixture.detectChanges();
    http.expectOne('/api/roles').flush(screen);
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MemberRoles],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it("shows the member's roles and offers the others", async () => {
    const element = await render();
    const options = [...(element.querySelector('select') as HTMLSelectElement).options].map(
      (option) => option.textContent?.trim(),
    );

    expect(element.querySelector('[aria-label="Take Pod Manager from Priya"]')).not.toBeNull();
    expect(options).toEqual(['Choose a role', 'Admin', 'Closer']);
  });

  it('lets nobody change their own roles (AC-6)', async () => {
    const element = await render(true);

    expect(element.querySelector('select')).toBeNull();
    expect(element.querySelector('[aria-label="Take Pod Manager from Priya"]')).toBeNull();
    expect(element.textContent).toContain("You can't change your own roles");
  });
});
