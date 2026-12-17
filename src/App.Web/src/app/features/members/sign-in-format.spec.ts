import { MemberSignIn } from './members.models';
import { canInvite, expiryText, lastSignInText, statusLabel, statusTone } from './sign-in-format';

const base: MemberSignIn = {
  isActive: true,
  status: 'NotInvited',
  lastSignInAt: null,
  invitationExpiresAt: null,
};

describe('sign-in wording (REQ-SETUP-005)', () => {
  it('words each status with its colour, and Inactive over any status', () => {
    expect([statusLabel(base), statusTone(base)]).toEqual(['Not invited', 'neutral']);
    expect(statusLabel({ ...base, status: 'Invited' })).toBe('Invited');
    expect(statusTone({ ...base, status: 'Expired' })).toBe('warning');
    expect(statusTone({ ...base, status: 'Joined' })).toBe('success');
    expect(statusLabel({ ...base, status: 'Joined', isActive: false })).toBe('Inactive');
  });

  it('offers Invite only to active members who are not invited or whose link expired (AC-1)', () => {
    expect(canInvite(base, null)).toBe(true);
    expect(canInvite({ ...base, status: 'Expired' }, null)).toBe(true);
    expect(canInvite({ ...base, status: 'Invited' }, null)).toBe(false);
    expect(canInvite({ ...base, status: 'Joined' }, null)).toBe(false);
    expect(canInvite({ ...base, isActive: false }, null)).toBe(false);
    expect(canInvite(base, '2026-12-01')).toBe(false);
  });

  it('shows the last sign-in and the link expiry (AC-2, AC-11)', () => {
    expect(lastSignInText(base)).toBe('Never');
    expect(lastSignInText({ ...base, lastSignInAt: '2026-12-16T09:30:00Z' })).toContain(
      '16 Dec 2026',
    );
    expect(expiryText(base)).toBeNull();
    const pending = {
      ...base,
      status: 'Invited' as const,
      invitationExpiresAt: '2026-12-24T09:00:00Z',
    };
    expect(expiryText(pending)).toBe('Link expires 24 Dec 2026');
    expect(expiryText({ ...pending, status: 'Expired' })).toBe('Link expired 24 Dec 2026');
  });
});
