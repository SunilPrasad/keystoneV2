import { PermissionScope } from '../../core/session';
import { Access, Role, RoleAccess } from './roles.models';

/** Whose data an access covers, in the words the Roles screen uses (glossary: Scope). */
export const scopeOptions: { value: PermissionScope; label: string }[] = [
  { value: 'Own', label: 'Own: only their own' },
  { value: 'Pod', label: 'Pod: their pod' },
  { value: 'Team', label: 'Team: their team' },
  { value: 'Company', label: 'Company: everyone' },
];

/** The access list grouped by area (Home, Deals, People...), keeping the API's order. */
export function byArea(accesses: Access[]): { area: string; accesses: Access[] }[] {
  const groups: { area: string; accesses: Access[] }[] = [];
  for (const access of accesses) {
    const group = groups.find((row) => row.area === access.area);
    if (group) {
      group.accesses.push(access);
    } else {
      groups.push({ area: access.area, accesses: [access] });
    }
  }

  return groups;
}

/** "View deals · Pod", or just the name for a company-wide access. */
export function accessText(granted: RoleAccess, accesses: Access[]): string {
  const access = accesses.find((row) => row.code === granted.code);
  const name = access?.name ?? granted.code;
  return access?.isCompanyOnly ? name : `${name} · ${granted.scope}`;
}

/** AC-11: the warning shown when a sensitive access is given. */
export function sensitiveWarning(access: Access): string {
  return access.code === 'salaries.view'
    ? 'This lets people see salaries.'
    : 'Give this access with care.';
}

/** AC-7: what deleting a role does to the people who have it. */
export function deleteText(role: Role): string {
  const count = role.people.length;
  if (count === 0) {
    return 'Nobody has this role.';
  }

  return `${count === 1 ? '1 person has' : `${count} people have`} this role. They will lose its access.`;
}

/**
 * Common sales role names offered as one-click suggestions. A suggested role starts with no accesses, like a typed
 * one: the Admin ticks them. Nothing is added until picked, so a company still has only the Admin role at first.
 */
export const suggestedRoles = [
  'Sales Executive',
  'Sales Coordinator',
  'Team Leader',
  'Pod Manager',
  'Sales Manager',
  'Senior Sales Manager',
  'Accounts',
  'HR',
];
