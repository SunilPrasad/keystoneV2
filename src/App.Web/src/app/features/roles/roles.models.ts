import { PermissionScope } from '../../core/session';

/** Matches the API's RolesResponse (REQ-SETUP-004). */
export interface Roles {
  roles: Role[];
  /** The accesses a role can be given, in screen order. */
  accesses: Access[];
  /** Everyone in the company, who can be given a role. */
  people: RolePerson[];
}

/** The Admin role lists no accesses: it has every one, for the whole company. */
export interface Role {
  id: string;
  name: string;
  isAdmin: boolean;
  accesses: RoleAccess[];
  people: RolePerson[];
}

export interface RoleAccess {
  code: string;
  scope: PermissionScope;
}

export interface Access {
  code: string;
  name: string;
  area: string;
  isSensitive: boolean;
  /** A company-wide action: always given for the whole company, so it has no scope to choose. */
  isCompanyOnly: boolean;
}

export interface RolePerson {
  memberId: string;
  name: string;
}

export interface RoleRequest {
  name: string;
  accesses: { code: string; scope: PermissionScope | null }[];
}
