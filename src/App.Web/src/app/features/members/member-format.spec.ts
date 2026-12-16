import { changeText, changeTitle } from './member-format';
import { MemberChange } from './members.models';

describe('member change history wording (REQ-SETUP-003b)', () => {
  const change = (kind: MemberChange['kind'], fromMonth: string | null): MemberChange => ({
    kind,
    fromMonth,
    changedAt: '2026-12-17T10:42:00Z',
    changedBy: 'Asha Admin',
    items: [],
  });

  it('titles each kind of change', () => {
    expect(changeTitle(change('RosterChanged', '2026-11'))).toBe('Change from Nov 2026');
    expect(changeTitle(change('WeeklyOffChanged', '2027-01'))).toBe('Weekly off from Jan 2027');
    expect(changeTitle(change('RemovedFromPod', '2027-01'))).toBe(
      'Removed from pod · out from Jan 2027',
    );
    expect(changeTitle(change('RemovedFromCompany', '2027-01'))).toBe(
      'Removed from company · out from Jan 2027',
    );
  });

  it('words a pay rise, a pod move and the ticks (AC-4)', () => {
    expect(changeText({ field: 'pay', before: '40000.00', after: '45000.00' })).toBe(
      'Pay: ₹40,000 → ₹45,000',
    );
    expect(changeText({ field: 'pod', before: 'Pod A', after: 'Pod B' })).toBe(
      'Pod: Pod A → Pod B',
    );
    expect(changeText({ field: 'position', before: 'SalesExecutive', after: 'Manager' })).toBe(
      'Position: SE → ASM',
    );
    expect(changeText({ field: 'inPodPay', before: 'true', after: 'false' })).toBe(
      'In Pod Pay turned off',
    );
    expect(changeText({ field: 'canCloseDeals', before: null, after: 'true' })).toBe(
      'Can close deals',
    );
  });

  it('words weekly off and joining', () => {
    expect(changeText({ field: 'weeklyOff', before: 'TeamDefault', after: 'Sunday' })).toBe(
      'Weekly off: Team default → Sunday',
    );
    expect(changeText({ field: 'joined', before: null, after: '2026-04-01' })).toBe(
      'Joined 1 Apr 2026',
    );
  });
});
