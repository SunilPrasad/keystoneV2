# Glossary

Use these words, and only these, in specs, C#, SQL, Angular and the UI.

| Term | Meaning | Code / SQL |
|---|---|---|
| Company | A customer that has bought the subscription. Called a tenant in code. | `Tenant`, `tenants` |
| Team | A business unit inside a company, for example Rentals. Has a team type. | `Team`, `teams` |
| Team type | The built-in flow a team follows: Rentals, ISD, P2, Service. | `TeamType` |
| Pod | A group inside a team with its own funnel plan and target. A team has one or more pods. | `Pod`, `pods` |
| Member | A person in the company: on the sales side, an admin, or both. One row per person, never duplicated. Holds their login (Auth0 id) once they accept their invitation. | `Member`, `members` |
| Position | Where a member sits: Senior Manager (over all pods of a team), Manager, Sales Executive, Sales Coordinator. | `Position` |
| Roster | The dated record of where each member sits and what they are paid: one roster line per period (team, pod, position, fixed pay, from month, until month). The source of truth for any month. | `RosterLine`, `roster` |
| Fixed pay | A member's monthly fixed salary. | `FixedPay`, `fixed_pay` |
| Pod Pay | Sum of the fixed pay of a pod's Manager and Sales Executives for a month. Sales Coordinators are not included. Always calculated, never stored. | `PodPay` |
| Login | A person's sign-in identity (Auth0 id), stored on the member. | `Member.Auth0Id`, `members.auth0_id` |
| Security group | A named set of permissions, each with a scope, that members are added to. | `SecurityGroup`, `security_groups` |
| Admin group | The built-in security group with every permission at Company scope. Cannot be edited or deleted. | `is_system = true` |
| Permission | One action the app checks, for example `deals.edit`. The list is fixed by the product. | `Permission`, `permissions` |
| Scope | Whose data a permission covers: Own, Pod, Team or Company. | `PermissionScope` |
| Invitation | An email asking a member to sign in for the first time. | `Invitation`, `invitations` |
| Audit log | The record of important changes: who, when, what, before and after. | `AuditEntry`, `audit_log` |
| Month | A calendar month, stored as its first day. | `MonthKey` |
