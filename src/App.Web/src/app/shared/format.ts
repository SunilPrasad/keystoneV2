/** Formatting for amounts and dates the API sends. The screen shows money; it never calculates it. */
const rupees = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
});

/** "₹1,34,000", in the Indian grouping. */
export function money(amount: number | null): string {
  return amount === null ? '' : rupees.format(amount);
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
