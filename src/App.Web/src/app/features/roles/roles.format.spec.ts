import { Access, Role } from './roles.models';
import { accessText, byArea, deleteText, sensitiveWarning } from './roles.format';

const accesses: Access[] = [
  { code: 'home.view', name: 'View Home', area: 'Home', isSensitive: false, isCompanyOnly: false },
  {
    code: 'deals.view',
    name: 'View deals',
    area: 'Deals',
    isSensitive: false,
    isCompanyOnly: false,
  },
  {
    code: 'deals.close',
    name: 'Close deals',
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
];

const role = (people: number): Role => ({
  id: 'r1',
  name: 'Pod Manager',
  isAdmin: false,
  accesses: [],
  people: Array.from({ length: people }, (_, index) => ({
    memberId: `m${index}`,
    name: `P${index}`,
  })),
});

describe('roles format (REQ-SETUP-004)', () => {
  it('groups the access list by area in the API order', () => {
    expect(byArea(accesses).map((group) => [group.area, group.accesses.length])).toEqual([
      ['Home', 1],
      ['Deals', 2],
      ['People', 1],
      ['Company', 1],
    ]);
  });

  it('shows the scope only where it can be chosen', () => {
    expect(accessText({ code: 'deals.view', scope: 'Pod' }, accesses)).toBe('View deals · Pod');
    expect(accessText({ code: 'settings.manage', scope: 'Company' }, accesses)).toBe(
      'Company settings',
    );
  });

  it('warns when salaries can be seen (AC-11)', () => {
    expect(sensitiveWarning(accesses[3])).toBe('This lets people see salaries.');
  });

  it('says how many people lose a deleted role (AC-7)', () => {
    expect(deleteText(role(0))).toBe('Nobody has this role.');
    expect(deleteText(role(1))).toBe('1 person has this role. They will lose its access.');
    expect(deleteText(role(3))).toBe('3 people have this role. They will lose its access.');
  });
});
