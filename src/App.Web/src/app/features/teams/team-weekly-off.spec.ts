import {
  choiceValue,
  describe as describeChoice,
  toRequest,
  weeklyOffChoices,
} from './team-weekly-off';

describe('team weekly off choices (REQ-SETUP-002 AC-4)', () => {
  it('offers the company default (named), every day, and none', () => {
    const labels = weeklyOffChoices('Tuesday').map((option) => option.label);

    expect(labels[0]).toBe('Company default (Tuesday)');
    expect(labels).toContain('Sunday');
    expect(labels.at(-1)).toBe('No weekly off day');
  });

  it('turns a choice into the request the API expects, and back', () => {
    expect(toRequest('', '2027-01')).toEqual({
      choice: 'CompanyDefault',
      day: null,
      fromMonth: '2027-01',
    });
    expect(toRequest('None', '2027-01')).toEqual({
      choice: 'None',
      day: null,
      fromMonth: '2027-01',
    });
    expect(toRequest('Sunday', '2027-01')).toEqual({
      choice: 'Day',
      day: 'Sunday',
      fromMonth: '2027-01',
    });
    expect(choiceValue({ choice: 'Day', day: 'Sunday' })).toBe('Sunday');
    expect(describeChoice({ choice: 'CompanyDefault', day: null }, 'Tuesday')).toBe(
      'Company default (Tuesday)',
    );
  });
});
