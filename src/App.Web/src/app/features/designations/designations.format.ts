import { Designation } from './designations.models';

/** AC-4: the delete confirmation names how many people lose the designation. */
export function deleteText(designation: Designation): string {
  if (designation.people === 0) return 'Nobody has this designation.';
  const who = designation.people === 1 ? '1 person has' : `${designation.people} people have`;
  return `${who} this designation. They will be left without one.`;
}
