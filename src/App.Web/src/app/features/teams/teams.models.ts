import { DayOfWeek } from '../../shared/calendar';

/** Matches the API's records in App.Api/Features/Teams (REQ-SETUP-002). Months are "yyyy-MM". */
export type TeamWeeklyOffChoice = 'CompanyDefault' | 'Day' | 'None';

/** Who is in a pod this month, ASM first (REQ-SETUP-003). Names and positions only. */
export interface PodMember {
  id: string;
  name: string;
  position: 'SeniorManager' | 'Manager' | 'SalesExecutive' | 'SalesCoordinator';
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
