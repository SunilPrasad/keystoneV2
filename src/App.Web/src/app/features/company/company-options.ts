import { DayOfWeek } from './company.models';

export interface Option<T> {
  label: string;
  value: T;
}

export const monthOptions: Option<number>[] = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
].map((label, index) => ({ label, value: index + 1 }));

export const weeklyOffOptions: Option<DayOfWeek | null>[] = [
  { label: 'No weekly off day', value: null },
  ...(
    ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'] as DayOfWeek[]
  ).map((day) => ({
    label: day,
    value: day,
  })),
];

/** The current month and the next 12, as "yyyy-MM" with a readable label. A change can't start in the past. */
export function upcomingMonths(currentMonth: string, count = 13): Option<string>[] {
  const [year, month] = currentMonth.split('-').map(Number);
  return Array.from({ length: count }, (_, offset) => {
    const date = new Date(Date.UTC(year, month - 1 + offset, 1));
    const value = `${date.getUTCFullYear()}-${String(date.getUTCMonth() + 1).padStart(2, '0')}`;
    const label = date.toLocaleDateString('en-GB', {
      month: 'long',
      year: 'numeric',
      timeZone: 'UTC',
    });
    return { label, value };
  });
}

/** Time zones the browser knows (the API checks the choice again). */
export function timeZoneOptions(current: string): Option<string>[] {
  const zones =
    typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : [];
  const all = zones.includes(current) ? zones : [current, ...zones];
  return all.map((zone) => ({ label: zone.replaceAll('_', ' '), value: zone }));
}

export function monthLabel(month: string): string {
  return upcomingMonths(month, 1)[0].label;
}
