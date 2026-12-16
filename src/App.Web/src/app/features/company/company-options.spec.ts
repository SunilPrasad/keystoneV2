import { monthLabel, upcomingMonths, weeklyOffOptions } from './company-options';

describe('company options (REQ-SETUP-001)', () => {
  it('offers the current month and the next 12, never a past month (AC-7)', () => {
    const months = upcomingMonths('2026-12');

    expect(months).toHaveLength(13);
    expect(months[0]).toEqual({ label: 'December 2026', value: '2026-12' });
    expect(months[1].value).toBe('2027-01');
    expect(months[12].value).toBe('2027-12');
  });

  it('labels a month in words', () => {
    expect(monthLabel('2027-01')).toBe('January 2027');
  });

  it('lets a company have no weekly off day (AC-6, AC-7)', () => {
    expect(weeklyOffOptions[0]).toEqual({ label: 'No weekly off day', value: null });
    expect(weeklyOffOptions.map((option) => option.value)).toContain('Tuesday');
  });
});
