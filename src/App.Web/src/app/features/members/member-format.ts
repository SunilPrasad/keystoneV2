import { Option } from '../../shared/calendar';
import { Position, RosterLine } from './members.models';

/** The words screens use for positions (glossary). */
export const positionLabels: Record<Position, string> = {
  SeniorManager: 'Senior Manager',
  Manager: 'ASM',
  SalesExecutive: 'SE',
  SalesCoordinator: 'SC',
};

export const positionOptions: Option<Position>[] = (
  ['Manager', 'SalesExecutive', 'SalesCoordinator', 'SeniorManager'] as Position[]
).map((value) => ({ value, label: positionLabels[value] }));

/** "In Pod Pay" and "Can close deals" start ticked for the ASM and SEs; the person filling the form decides. */
export function ticksFor(position: Position): boolean {
  return position === 'Manager' || position === 'SalesExecutive';
}

const rupees = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
});

/** Shows money the API sent; the screen never calculates pay. */
export function money(amount: number | null): string {
  return amount === null ? '' : rupees.format(amount);
}

/** "Apr 2026", short for lists. */
export function shortMonth(month: string): string {
  const [year, number] = month.split('-').map(Number);
  return new Date(Date.UTC(year, number - 1, 1)).toLocaleDateString('en-GB', {
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  });
}

/** "Apr 2026 – Oct 2026" or "From Nov 2026". */
export function months(line: Pick<RosterLine, 'fromMonth' | 'untilMonth'>): string {
  return line.untilMonth
    ? `${shortMonth(line.fromMonth)} – ${shortMonth(line.untilMonth)}`
    : `From ${shortMonth(line.fromMonth)}`;
}

/** "2026-11" → "2026-11-30": people leave on the last day of a month. */
export function lastDayOf(month: string): string {
  const [year, number] = month.split('-').map(Number);
  const day = new Date(Date.UTC(year, number, 0)).getUTCDate();
  return `${month}-${String(day).padStart(2, '0')}`;
}

/** "2026-04-01" → "1 Apr 2026". */
export function longDate(date: string): string {
  const [year, month, day] = date.split('-').map(Number);
  return new Date(Date.UTC(year, month - 1, day)).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  });
}
