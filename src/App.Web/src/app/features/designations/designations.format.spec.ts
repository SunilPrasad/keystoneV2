import { deleteText } from './designations.format';

describe('designation words (REQ-SETUP-008 AC-4)', () => {
  it('says how many people are left without the designation', () => {
    expect(deleteText({ id: 'd', name: 'SE', people: 0 })).toBe('Nobody has this designation.');
    expect(deleteText({ id: 'd', name: 'SE', people: 1 })).toBe(
      '1 person has this designation. They will be left without one.',
    );
    expect(deleteText({ id: 'd', name: 'SE', people: 4 })).toBe(
      '4 people have this designation. They will be left without one.',
    );
  });
});
