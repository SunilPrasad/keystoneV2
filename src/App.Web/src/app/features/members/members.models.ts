import { DayOfWeek } from '../../shared/calendar';

/** Matches the API's records in App.Api/Features/Members (REQ-SETUP-003). Months are "yyyy-MM". */
export type MemberWeeklyOffChoice = 'TeamDefault' | 'Day' | 'None';

/** A member and where they sit this month. Fixed pay is null when the viewer may not see pay. */
export interface MemberRow {
  id: string;
  name: string;
  email: string;
  joinedDate: string;
  leftDate: string | null;
  /** REQ-SETUP-008: a label only, from the company's own list. */
  designationId: string | null;
  designation: string | null;
  teamId: string | null;
  teamName: string | null;
  podId: string | null;
  podName: string | null;
  fixedPay: number | null;
  inPodPay: boolean | null;
  weeklyOffDay: DayOfWeek | null;
  isMe: boolean;
  canManage: boolean;
  signIn: MemberSignIn;
}

/** REQ-SETUP-005: where a member stands with signing in. */
export type LoginStatus = 'NotInvited' | 'Invited' | 'Expired' | 'Joined';

export interface MemberSignIn {
  isActive: boolean;
  status: LoginStatus;
  lastSignInAt: string | null;
  /** While a link is pending or just expired. */
  invitationExpiresAt: string | null;
}

/** The API's answer to inviting, cancelling or the Active switch. */
export interface MemberAccess {
  memberId: string;
  status: LoginStatus;
  isActive: boolean;
  lastSignInAt: string | null;
  invitationExpiresAt: string | null;
}

export function toSignIn(access: MemberAccess): MemberSignIn {
  return {
    isActive: access.isActive,
    status: access.status,
    lastSignInAt: access.lastSignInAt,
    invitationExpiresAt: access.invitationExpiresAt,
  };
}

export type MemberChangeKind =
  | 'Added'
  | 'RosterChanged'
  | 'DetailsEdited'
  | 'WeeklyOffChanged'
  | 'RemovedFromPod'
  | 'RemovedFromCompany';

/** One thing that changed. Values are plain data ("2026-11", "45000.00", "true", "Sunday") worded by the screen. */
export interface MemberChangeItem {
  field: string;
  before: string | null;
  after: string | null;
}

export interface MemberChange {
  kind: MemberChangeKind;
  fromMonth: string | null;
  changedAt: string;
  changedBy: string | null;
  items: MemberChangeItem[];
}

export interface PodSummary {
  teamId: string;
  teamName: string;
  podId: string;
  podName: string;
  podPay: number | null;
  warnings: string[];
}

export interface TeamOption {
  id: string;
  name: string;
  pods: { id: string; name: string }[];
}

export interface Members {
  currentMonth: string;
  canAdd: boolean;
  members: MemberRow[];
  pods: PodSummary[];
  teams: TeamOption[];
  designations: DesignationOption[];
  /** REQ-SETUP-005 AC-1: may send invitations and use the Active switch. */
  canManageLogins: boolean;
}

/** REQ-SETUP-008: for the designation picker. */
export interface DesignationOption {
  id: string;
  name: string;
}

export interface RosterLine {
  id: string;
  fromMonth: string;
  untilMonth: string | null;
  teamId: string;
  teamName: string;
  podId: string | null;
  podName: string | null;
  fixedPay: number | null;
  inPodPay: boolean;
}

export interface MemberDetail {
  id: string;
  name: string;
  email: string;
  joinedDate: string;
  leftDate: string | null;
  designationId: string | null;
  designation: string | null;
  currentMonth: string;
  isMe: boolean;
  canManage: boolean;
  canViewPay: boolean;
  weeklyOffChoice: MemberWeeklyOffChoice;
  weeklyOffDay: DayOfWeek | null;
  upcomingWeeklyOffChanges: {
    fromMonth: string;
    choice: MemberWeeklyOffChoice;
    day: DayOfWeek | null;
  }[];
  history: RosterLine[];
  changes: MemberChange[];
  warnings: string[];
  signIn: MemberSignIn;
  canManageLogins: boolean;
}

export interface RosterLineRequest {
  teamId: string;
  podId: string | null;
  fixedPay: number;
  inPodPay: boolean;
}

/** Members join this month. With a first line, startMonth ("yyyy-MM", this month or later) is when the pod place starts. */
export interface AddMemberRequest {
  name: string;
  email: string;
  firstLine: RosterLineRequest | null;
  startMonth: string | null;
  designationId: string | null;
}
