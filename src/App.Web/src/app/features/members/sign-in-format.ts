import { StatusTone } from '../../shared/ui/status-chip';
import { LoginStatus, MemberSignIn } from './members.models';

/** REQ-SETUP-005: how a member's sign-in access is worded on the members screens. */
const statuses: Record<LoginStatus, { label: string; tone: StatusTone }> = {
  NotInvited: { label: 'Not invited', tone: 'neutral' },
  Invited: { label: 'Invited', tone: 'accent' },
  Expired: { label: 'Expired', tone: 'warning' },
  Joined: { label: 'Joined', tone: 'success' },
};

export function statusLabel(signIn: MemberSignIn): string {
  return signIn.isActive ? statuses[signIn.status].label : 'Inactive';
}

export function statusTone(signIn: MemberSignIn): StatusTone {
  return signIn.isActive ? statuses[signIn.status].tone : 'neutral';
}

/** AC-1: an invitation can be sent (or sent again) to an active member who hasn't joined and isn't waiting on a link. */
export function canInvite(signIn: MemberSignIn, leftDate: string | null): boolean {
  return (
    signIn.isActive &&
    leftDate === null &&
    (signIn.status === 'NotInvited' || signIn.status === 'Expired')
  );
}

/** AC-11, for example "18 Dec 2026, 14:05", or "Never". */
export function lastSignInText(signIn: MemberSignIn): string {
  return signIn.lastSignInAt === null ? 'Never' : dateTime(signIn.lastSignInAt);
}

/** "Link expires 24 Dec 2026" while pending, "Link expired 24 Dec 2026" after. */
export function expiryText(signIn: MemberSignIn): string | null {
  if (signIn.invitationExpiresAt === null) {
    return null;
  }

  const day = new Date(signIn.invitationExpiresAt).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });
  return signIn.status === 'Expired' ? `Link expired ${day}` : `Link expires ${day}`;
}

/** "Invitation sent to Riya (riya@example.com). The link works until 24 Dec 2026." */
export function invitationSentText(
  name: string,
  email: string,
  access: { invitationExpiresAt: string | null },
): string {
  const until =
    access.invitationExpiresAt === null
      ? ''
      : ` The link works until ${day(access.invitationExpiresAt)}.`;
  return `Invitation sent to ${name} (${email}).${until}`;
}

function day(value: string): string {
  return new Date(value).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  });
}

function dateTime(value: string): string {
  return new Date(value).toLocaleString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}
