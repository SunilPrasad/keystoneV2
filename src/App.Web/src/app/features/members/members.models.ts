import { DayOfWeek } from '../../shared/calendar';

/** Matches the API's records in App.Api/Features/Members (REQ-SETUP-003). Months are "yyyy-MM". */
export type Position = 'SeniorManager' | 'Manager' | 'SalesExecutive' | 'SalesCoordinator';

export type MemberWeeklyOffChoice = 'TeamDefault' | 'Day' | 'None';

/** A member and where they sit this month. Fixed pay is null when the viewer may not see pay. */
export interface MemberRow {
  id: string;
  name: string;
  email: string;
  joinedDate: string;
  leftDate: string | null;
  teamId: string | null;
  teamName: string | null;
  podId: string | null;
  podName: string | null;
  position: Position | null;
  fixedPay: number | null;
  inPodPay: boolean | null;
  canCloseDeals: boolean | null;
  weeklyOffDay: DayOfWeek | null;
  /** The month ("yyyy-MM") they moved into their current pod; null with no pod this month. */
  inPodSince: string | null;
  status: MemberStatus;
  isMe: boolean;
  canManage: boolean;
}

export type MemberStatus = 'Working' | 'Leaving' | 'Left';

export type MemberChangeKind =
  'Added' | 'RosterChanged' | 'DetailsEdited' | 'WeeklyOffChanged' | 'Leaving';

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
  asmName: string | null;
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
}

export interface RosterLine {
  id: string;
  fromMonth: string;
  untilMonth: string | null;
  teamId: string;
  teamName: string;
  podId: string | null;
  podName: string | null;
  position: Position;
  fixedPay: number | null;
  inPodPay: boolean;
  canCloseDeals: boolean;
}

export interface MemberDetail {
  id: string;
  name: string;
  email: string;
  joinedDate: string;
  leftDate: string | null;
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
}

export interface RosterLineRequest {
  teamId: string;
  podId: string | null;
  position: Position;
  fixedPay: number;
  inPodPay: boolean;
  canCloseDeals: boolean;
}

export interface AddMemberRequest {
  name: string;
  email: string;
  joinedDate: string;
  firstLine: RosterLineRequest | null;
}
