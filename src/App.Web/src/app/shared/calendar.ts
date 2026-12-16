/** Calendar helpers shared by screens. Months travel as "yyyy-MM", as the API sends them. */
export type DayOfWeek =
  'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface Option<T> {
  label: string;
  value: T;
}

/** Monday first, as people read a week. */
export const weekDays: DayOfWeek[] = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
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

export function monthLabel(month: string): string {
  return upcomingMonths(month, 1)[0].label;
}

/** "2026-12" moved by a number of months, for example -1 → "2026-11" and 1 → "2027-01". */
export function shiftMonth(month: string, months: number): string {
  const [year, number] = month.split('-').map(Number);
  const date = new Date(Date.UTC(year, number - 1 + months, 1));
  return `${date.getUTCFullYear()}-${String(date.getUTCMonth() + 1).padStart(2, '0')}`;
}
