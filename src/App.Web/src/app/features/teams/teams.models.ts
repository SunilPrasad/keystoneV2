import { DayOfWeek } from '../../shared/calendar';

/** Matches the API's records in App.Api/Features/Teams (REQ-SETUP-002). Months are "yyyy-MM". */
export type TeamWeeklyOffChoice = 'CompanyDefault' | 'Day' | 'None';

/** Who is in a pod this month, by name (REQ-SETUP-003). Names and designations (labels only, REQ-SETUP-008) only. */
export interface PodMember {
  id: string;
  name: string;
  designation: string | null;
}

export interface Pod {
  id: string;
  name: string;
  members: PodMember[];
}

export interface TeamWeeklyOffChange {
  fromMonth: string;
  choice: TeamWeeklyOffChoice;
  day: DayOfWeek | null;
}

export interface Team {
  id: string;
  name: string;
  weeklyOffChoice: TeamWeeklyOffChoice;
  weeklyOffDay: DayOfWeek | null;
  upcomingWeeklyOffChanges: TeamWeeklyOffChange[];
  pods: Pod[];
}

export interface Teams {
  currentMonth: string;
  companyWeeklyOffDay: DayOfWeek | null;
  teams: Team[];
}

export interface TeamWeeklyOffRequest {
  choice: TeamWeeklyOffChoice;
  day: DayOfWeek | null;
  fromMonth: string;
}
