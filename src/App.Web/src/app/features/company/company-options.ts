import { DayOfWeek, Option, weekDays } from '../../shared/calendar';

export type { Option } from '../../shared/calendar';
export { monthLabel, upcomingMonths } from '../../shared/calendar';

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
  ...weekDays.map((day) => ({ label: day, value: day as DayOfWeek | null })),
];

/** Time zones the browser knows (the API checks the choice again). */
export function timeZoneOptions(current: string): Option<string>[] {
  const zones =
    typeof Intl.supportedValuesOf === 'function' ? Intl.supportedValuesOf('timeZone') : [];
  const all = zones.includes(current) ? zones : [current, ...zones];
  return all.map((zone) => ({ label: zone.replaceAll('_', ' '), value: zone }));
}
