import { Option } from '../../shared/calendar';
import { MemberChange, MemberChangeItem, Position, RosterLine } from './members.models';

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

/** "Team default", "None" or the day, as a member's weekly off reads. */
function weeklyOffWord(value: string | null): string {
  if (value === 'TeamDefault' || value === null) return 'Team default';
  if (value === 'None') return 'No weekly off day';
  return value;
}

/** The heading of a history entry (REQ-SETUP-003b). */
export function changeTitle(change: MemberChange): string {
  const from = change.fromMonth ? shortMonth(change.fromMonth) : '';
  switch (change.kind) {
    case 'Added':
      return 'Added';
    case 'RosterChanged':
      return `Change from ${from}`;
    case 'DetailsEdited':
      return 'Details edited';
    case 'WeeklyOffChanged':
      return `Weekly off from ${from}`;
    case 'Leaving':
      return 'Leaving recorded';
  }
}

/** One line of a history entry, for example "Pay: ₹40,000 → ₹45,000" or "In Pod Pay turned off". */
export function changeText(item: MemberChangeItem): string {
  const arrow = (word: string, show: (value: string) => string) =>
    item.before === null
      ? `${word}: ${item.after === null ? '—' : show(item.after)}`
      : `${word}: ${show(item.before)} → ${item.after === null ? '—' : show(item.after)}`;
  const tick = (on: string, off: string) =>
    item.before === null
      ? item.after === 'true'
        ? on
        : off
      : `${on} turned ${item.after === 'true' ? 'on' : 'off'}`;

  switch (item.field) {
    case 'joined':
      return `Joined ${item.after ? longDate(item.after) : ''}`;
    case 'team':
      return arrow('Team', (value) => value);
    case 'pod':
      return arrow('Pod', (value) => value);
    case 'position':
      return arrow('Position', (value) => positionLabels[value as Position] ?? value);
    case 'pay':
      return arrow('Pay', (value) => money(Number(value)));
    case 'inPodPay':
      return tick('In Pod Pay', 'Not in Pod Pay');
    case 'canCloseDeals':
      return tick('Can close deals', "Can't close deals");
    case 'name':
      return arrow('Name', (value) => value);
    case 'email':
      return arrow('Email', (value) => value);
    case 'weeklyOff':
      return `Weekly off: ${weeklyOffWord(item.before)} → ${weeklyOffWord(item.after)}`;
    case 'leftDate':
      return item.before === null
        ? `Leaves on ${item.after ? longDate(item.after) : ''}`
        : `Leaving date ${longDate(item.before)} → ${item.after ? longDate(item.after) : '—'}`;
    default:
      return item.field;
  }
}

/** "by Asha Admin · 17 Dec 2026, 10:42", in the viewer's own time. */
export function changeMeta(change: MemberChange): string {
  const when = new Date(change.changedAt).toLocaleString('en-GB', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
  return change.changedBy ? `by ${change.changedBy} · ${when}` : when;
}
