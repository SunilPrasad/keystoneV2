# REQ-PLAT-001 Foundation data: company, teams, pods, members and security groups

Status: Draft (database only; screens and API come in later requirements)

## Purpose

Every later feature needs to know which company a row belongs to, how the company is organised (team → pod → member), what each member's position and pay was in any month, and what each member may do. This requirement creates those tables and the rules the database itself guarantees.

## Structure

```
Company (tenant)
 └── Team (type: Rentals, ISD, P2, Service) ── one or more Pods
       ├── People in the team but in no pod
       └── Pod
             └── People in the pod: any mix; Pod Pay = the fixed pay of those with "In Pod Pay" ticked
```

REQ-SETUP-008 replaced the fixed positions (Senior Manager, Manager, Sales Executive, Sales Coordinator) with
company-defined designations, which are labels only. AC-2.2 and the position part of AC-2.3 no longer apply.

## Tables

Shared by all companies: `tenants`, `permissions`.
Owned by each company: `teams`, `pods`, `members`, `roster`, `security_groups`, `security_group_permissions`, `security_group_members`, `invitations`, `audit_log`.

Standard columns on company-owned tables: `tenant_id`, `id`, `created_at`, `created_by`, and for business records `deleted_at`, `deleted_by` (soft delete). `created_by` and `deleted_by` point at a member; empty means the system did it. `audit_log` uses only `created_at` and `created_by`; the two link tables (`security_group_permissions`, `security_group_members`) are deleted outright, and each change is written to the audit log.

Two tables describe a person:

- `members`: who the person is. One row per person per company, never duplicated: name, email, joining and leaving dates. Their login lives in `logins` (REQ-PLAT-003).
- `roster`: where the person sits and what they are paid. One line per period: team, pod, position, fixed pay, from month, until month.

A change entered in advance ("from January") takes effect on its own, and past months never change. Because the person is never duplicated, their login, invitation and security groups always point at one row (the old app's bug #115 came from a person having several roster rows with the same email).

Logins are a separate platform table since REQ-PLAT-003 (one email is one login and one company).

## Acceptance criteria

| ID | Criterion |
|---|---|
| AC-1.1 | Connected as the application, a session for company A reads no rows of company B, and cannot insert, update or delete company B's rows, in every company-owned table. |
| AC-1.2 | A session with no company set reads no rows and can write none. |
| AC-1.3 | Every company-owned table has `tenant_id`, row level security enabled and forced, and exactly one policy, named `tenant_isolation`. |
| AC-1.4 | A row cannot point at another company's row (every foreign key includes `tenant_id`). |
| AC-2.1 | A member cannot have two roster lines in force in the same month. Example: lines Apr-2026 to Oct-2026 and Nov-2026 onwards are accepted; a further line from Oct-2026 is refused. |
| AC-2.2 | ~~A pod cannot have two Managers in the same month.~~ Removed by REQ-SETUP-008. |
| AC-2.3 | A roster line's pod, when it has one, belongs to the line's team. (The pod is optional for everyone since REQ-SETUP-008.) |
| AC-2.4 | Roster lines start on the 1st of a month; an end month, when given, is the 1st of a month and not before the start. |
| AC-2.5 | Fixed pay is stored to the paisa (`numeric(14,2)`) and cannot be negative. |
| AC-3.1 | Team names are unique within a company, pod names within a team, security group names within a company. Deleted rows do not block a name. |
| AC-3.2 | A member email is unique within a company, ignoring capitals. (Logins moved to their own table in REQ-PLAT-003: one email is one login across all companies, one login per member.) |
| AC-3.3 | A company has exactly one Admin group at most, enforced by the database; the Admin group is created with the company. |
| AC-3.4 | Each permission appears once per group; each member appears once per group. |
| AC-4.1 | At most one Pending invitation per email per company. The invitation stores only a hash of the secret link. |
| AC-4.2 | The application can add audit log entries but cannot change or delete them. |
| AC-4.3 | The application can read but not change `tenants` and `permissions`, and sees only its own company's row in `tenants`. |

## Rules for later requirements (not enforced by the database)

- A pod must have exactly one Manager and at least one Sales Executive in a month: checked by the API when members are saved, shown as a warning while a pod is being set up.
- At least one member must stay in the Admin group; members cannot change their own groups: API.
- Leavers lose access from the day after their leaving date: API membership lookup.
- Finding a person's companies at first sign-in, and an invitation from its link, needs one narrow lookup across companies (the company is not known yet). It belongs to the sign-in requirement, in the platform module, and must be agreed before it is built.

## Assumptions (confirm or change)

1. Team types are a fixed list (Rentals, ISD, P2, Service); the team's name is free text.
2. A member is in one team and one pod at a time.
3. Subscription purchase and billing are out of scope; companies are created by the platform.
4. "Team email" means each member's own email, used for their invitation.
5. Admin members outside sales have no roster lines.
