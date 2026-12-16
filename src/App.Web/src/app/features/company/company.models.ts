/** Matches the API's records in App.Api/Features/Company (REQ-SETUP-001). Months are "yyyy-MM". */
export type DayOfWeek =
  'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface CompanySummary {
  name: string;
  financialYear: string;
  currentMonth: string;
}

export interface WeeklyOffChange {
  fromMonth: string;
  day: DayOfWeek | null;
}

export interface CompanySettings {
  name: string;
  timeZone: string;
  financialYearStartMonth: number;
  financialYearLocked: boolean;
  currentFinancialYear: string;
  currentMonth: string;
  weeklyOffDay: DayOfWeek | null;
  upcomingWeeklyOffChanges: WeeklyOffChange[];
}

export interface UpdateCompanySettings {
  name: string;
  timeZone: string;
  financialYearStartMonth: number;
  weeklyOffDay: DayOfWeek | null;
  weeklyOffFromMonth: string;
}
