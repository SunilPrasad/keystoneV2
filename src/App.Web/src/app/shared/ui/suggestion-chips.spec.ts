import { missingSuggestions } from './suggestion-chips';

describe('missingSuggestions', () => {
  it('leaves out names already taken, ignoring capitals and spaces', () => {
    expect(
      missingSuggestions(['Sales Executive', 'Team Leader', 'HR'], [' sales executive ', 'hr']),
    ).toEqual(['Team Leader']);
  });
});
