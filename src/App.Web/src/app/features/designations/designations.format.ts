import { Designation } from './designations.models';

/** AC-4: the delete confirmation names how many people lose the designation. */
export function deleteText(designation: Designation): string {
  if (designation.people === 0) return 'Nobody has this designation.';
  const who = designation.people === 1 ? '1 person has' : `${designation.people} people have`;
  return `${who} this designation. They will be left without one.`;
}

/**
 * Common sales titles offered as one-click suggestions on the Designations screen. Nothing is added until an Admin
 * picks one: a new company starts with no designations (AC-2), and these are labels only.
 */
export const suggestedDesignations = [
  'Sales Executive',
  'Senior Sales Executive',
  'Sales Coordinator',
  'Team Leader',
  'Assistant Sales Manager',
  'Sales Manager',
  'Senior Sales Manager',
];

/** The suggestions the company doesn't have yet, ignoring capitals. */
export function missingSuggestions(names: string[]): string[] {
  const taken = new Set(names.map((name) => name.trim().toLowerCase()));
  return suggestedDesignations.filter((name) => !taken.has(name.toLowerCase()));
}
