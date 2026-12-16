/** Short amounts and month tags for Home, in the PDF's style: "₹2.45L", "₹64k", "Dec-26". */
import { BrokerageZone } from './home.models';

const minus = '−';

/** "₹2.45L" from a lakh, "₹1.2Cr" from a crore, "₹64k" from a thousand, else "₹950"; negatives with a minus sign. */
export function shortMoney(amount: number): string {
  const sign = amount < 0 ? minus : '';
  const value = Math.abs(amount);
  if (value >= 1_00_00_000) return `${sign}₹${trim(value / 1_00_00_000)}Cr`;
  if (value >= 1_00_000) return `${sign}₹${trim(value / 1_00_000)}L`;
  if (value >= 1_000) return `${sign}₹${Math.round(value / 1_000)}k`;
  return `${sign}₹${Math.round(value)}`;
}

/** As shortMoney, with "+" in front of an amount above zero. */
export function signedShortMoney(amount: number): string {
  return amount > 0 ? `+${shortMoney(amount)}` : shortMoney(amount);
}

const monthNames = [
  'Jan',
  'Feb',
  'Mar',
  'Apr',
  'May',
  'Jun',
  'Jul',
  'Aug',
  'Sep',
  'Oct',
  'Nov',
  'Dec',
];

/** "2026-12" → "Dec-26". */
export function monthTag(month: string): string {
  const [year, number] = month.split('-').map(Number);
  return `${monthNames[number - 1]}-${String(year % 100).padStart(2, '0')}`;
}

/** "45%", or "—" without a target. */
export function percent(value: number | null): string {
  return value === null ? '—' : `${value}%`;
}

/** The token classes that colour a zone. */
export function zoneClass(zone: BrokerageZone | null): string {
  switch (zone) {
    case 'Poor':
      return 'bg-danger-bg text-danger';
    case 'Building':
      return 'bg-warning-bg text-warning';
    case 'Target':
      return 'bg-accent-tint text-accent';
    case 'Excellent':
      return 'bg-success-bg text-success';
    default:
      return 'bg-neutral-bg text-text-muted';
  }
}

/** Up to two decimals, without trailing zeros: 2.45, 4, 19.75. */
function trim(value: number): string {
  return String(Math.round(value * 100) / 100);
}
