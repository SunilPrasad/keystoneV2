import { DayOfWeek, Option, weekDays } from '../../shared/calendar';
import { TeamWeeklyOffChange, TeamWeeklyOffRequest } from './teams.models';

/** One select for the three choices: '' = company default, 'None', or a day. A native select holds text. */
export function weeklyOffChoices(companyDay: DayOfWeek | null): Option<string>[] {
  return [
    { label: `Company default (${companyDay ?? 'no weekly off day'})`, value: '' },
    ...weekDays.map((day) => ({ label: day, value: day })),
    { label: 'No weekly off day', value: 'None' },
  ];
}

export function toRequest(value: string, fromMonth: string): TeamWeeklyOffRequest {
  if (value === '') {
    return { choice: 'CompanyDefault', day: null, fromMonth };
  }

  return value === 'None'
    ? { choice: 'None', day: null, fromMonth }
    : { choice: 'Day', day: value as DayOfWeek, fromMonth };
}

export function choiceValue(change: Pick<TeamWeeklyOffChange, 'choice' | 'day'>): string {
  return change.choice === 'CompanyDefault'
    ? ''
    : change.choice === 'None'
      ? 'None'
      : (change.day ?? '');
}

/** "Sunday", "No weekly off day" or "Company default (Tuesday)". */
export function describe(
  change: Pick<TeamWeeklyOffChange, 'choice' | 'day'>,
  companyDay: DayOfWeek | null,
): string {
  return (
    weeklyOffChoices(companyDay).find((option) => option.value === choiceValue(change))?.label ?? ''
  );
}
