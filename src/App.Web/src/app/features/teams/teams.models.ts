import { DayOfWeek } from '../../shared/calendar';

/** Matches the API's records in App.Api/Features/Teams (REQ-SETUP-002). Months are "yyyy-MM". */
export type TeamWeeklyOffChoice = 'CompanyDefault' | 'Day' | 'None';

export interface Pod {
  id: string;
  name: string;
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
