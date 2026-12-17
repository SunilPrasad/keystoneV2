# Glossary

Use these words, and only these, in specs, C#, SQL, Angular and the UI.

| Term | Meaning | Code / SQL |
|---|---|---|
| Company | A customer that has bought the subscription. Called a tenant in code. | `Tenant`, `tenants` |
| Team | A business unit inside a company, for example Rentals. Every team follows the same flow (Rentals in this phase); there is no team type. Has its own weekly off day or follows the company default. | `Team`, `teams`, `team_weekly_off` |
| Pod | A group inside a team with its own funnel plan and target. A team has one or more pods. | `Pod`, `pods` |
| Member | A person in the company: on the sales side, an admin, or both. One row per person, never duplicated. Their sign-in identity is a separate login. | `Member`, `members` |
| Designation | A person's job title from the company's own list, such as "Sales Executive". At most one per person, with no history. A label only: no access, pay, target or check depends on it. (Replaces the fixed "position".) | `Designation`, `designations`, `members.designation_id` |
| Roster | The dated record of where each member sits and what they are paid: one roster line per period (team, pod if any, fixed pay, "In Pod Pay", from month, until month). The source of truth for any month. | `RosterLine`, `roster` |
| Fixed pay | A member's monthly fixed salary. | `FixedPay`, `fixed_pay` |
| Pod Pay | Sum of the fixed pay of the people in a pod with "In Pod Pay" ticked, for a month. The tick starts off and means the same for everyone. Always calculated, never stored. | `PodPay` |
| Login | A person's sign-in identity: email and password hash, linked to one member of one company. The sign-in directory. | `Login`, `logins` |
| Login session | One signed-in browser session; ending it signs that browser out. | `LoginSession`, `login_sessions` |
| Company settings | The settings a company edits itself: name, time zone, financial-year start, default weekly off day. | `CompanySettings`, `company_settings`, `company_weekly_off` |
| Financial year | The company's 12-month year, starting in its chosen month. Labelled "FY 2026-27" (or "FY 2026" when it starts in January). | `FinancialYear` |
| Weekly off day | The day of the week a person doesn't work. Company default, overridable per team and per person, changed from a chosen month. | `WeeklyOffChange`, `company_weekly_off` |
| Role | A company's own named set of accesses, each with a scope. A person can have several roles; their accesses add up and the wider scope wins. Roles decide access only, never pay or targets. (Was "security group".) | `Role`, `roles`, `role_permissions`, `role_members` |
| Admin role | The built-in role with every access at Company scope. Its name is fixed; it can't be changed or deleted and always has at least one person. The only role that manages roles. | `is_admin = true` |
| Access | One action the app checks, for example "Close deals". The list is fixed by the product; companies choose which roles get which. Called a permission in code. | `Permission`, `permissions` |
| Scope | Whose data a permission covers: Own, Pod, Team or Company. | `PermissionScope` |
| Invitation | An email asking a member to sign in for the first time. | `Invitation`, `invitations` |
| Audit log | The record of important changes: who, when, what, before and after. | `AuditEntry`, `audit_log` |
| Month | A calendar month, stored as its first day. | `MonthKey` |
