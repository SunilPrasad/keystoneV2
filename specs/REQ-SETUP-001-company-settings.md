# REQ-SETUP-001 Company settings

Status: Confirmed story (#9), spec for review (15-Dec-2026)

## Purpose

An Admin sets the company's name, time zone, financial year and default weekly off day. Every date, month list, year label and pace figure then follows the company's own calendar.

## Screen

Team setup › Company. It's the first step of onboarding and can be reopened later. The page header shows the company name and the current financial year to every member.

| Field | Rule | Default for a new company |
|---|---|---|
| Company name | Required, up to 200 characters, trimmed | Given when the company is created |
| Time zone | One of the IANA time zones (for example `Asia/Kolkata`) | Asia/Kolkata |
| Financial year starts in | A month, January to December. Locked once any target or deal exists | April |
| Default weekly off day | A day of the week, or none. A change applies from a month the Admin picks | Tuesday |

## Acceptance criteria

| ID | Criterion |
|---|---|
| AC-1 | Any signed-in member can read the company name and current financial year (for the header). Only members with **Change company settings** (`settings.manage`) can open and save the settings. Anyone else gets 403 and "You don't have permission to change company settings." |
| AC-2 | The company name can't be blank. Spaces at the start and end are removed. Over 200 characters is refused. Message: "Enter the company name." |
| AC-3 | The financial year follows the start month. With April, 15-Dec-2026 is in **FY 2026-27**, running Apr-2026 to Mar-2027. With January, the same date is in **FY 2026**. No year is built into the app. |
| AC-4 | The financial-year start can be changed until any target or deal is recorded for the company. After that the API refuses the change with 409 and "The financial year can't be changed after targets or deals are recorded." The screen shows the field read-only. |
| AC-5 | "Today" and the current month are worked out in the company's time zone. At 23:30 UTC on 31-Mar-2027 it is already 1-Apr-2027 in Asia/Kolkata, so the current financial year is FY 2027-28. |
| AC-6 | A new company starts with Tuesday as its weekly off day, from its first month. |
| AC-7 | A weekly off day change applies from the chosen month, and earlier months keep the old day. Example: Tuesday until Dec-2026, Sunday from Jan-2027. Dec-2026 resolves to Tuesday, Jan-2027 to Sunday. The from-month can't be earlier than the current month. |
| AC-8 | Every save writes one audit log entry with who, when, and the values before and after. A save with no changes writes nothing. |

## Worked examples (become tests)

| Start month | Date (company time) | Financial year | Runs |
|---|---|---|---|
| April | 15-Dec-2026 | FY 2026-27 | Apr-2026 to Mar-2027 |
| January | 15-Dec-2026 | FY 2026 | Jan-2026 to Dec-2026 |
| April | 31-Mar-2027 | FY 2026-27 | Apr-2026 to Mar-2027 |
| April | 1-Apr-2027 | FY 2027-28 | Apr-2027 to Mar-2028 |
| October | 15-Dec-2026 | FY 2026-27 | Oct-2026 to Sep-2027 |

| UTC time | Time zone | Company date |
|---|---|---|
| 31-Mar-2027 23:30 | Asia/Kolkata (UTC+5:30) | 1-Apr-2027 |
| 31-Mar-2027 18:00 | Asia/Kolkata | 31-Mar-2027 |

## Design

- **Domain** (pure functions, `App.Domain/Settings`): `FinancialYear.For(date, startMonth)` returns the year, label and first and last month. `CompanyCalendar.Today(utcNow, timeZone)`. `WeeklyOffSchedule.DayFor(month, changes)`.
- **Database:**
  - New company-owned table `company_settings`: one row per company, with name, time zone and FY start month.
  - New company-owned table `company_weekly_off`: from-month and day of week (nullable for "none"), one row per change, unique per from-month.
  - Both tables get the tenant filter, a forced RLS policy and isolation tests.
  - `tenants.name` stays as the platform's record of the customer. The name shown in the app comes from `company_settings`.
- **API:**
  - `GET /api/company/summary` (any signed-in member): the name and current financial year label.
  - `GET /api/company/settings` and `PUT /api/company/settings` (`settings.manage`).
  - The PUT takes the name, time zone, FY start month, and the weekly off day with its from-month.
- **Financial-year lock:** a single `IFinancialYearLock` check. Targets and deals don't exist yet, so it always answers "not locked". The Plan and Deals features will make it check their tables.
- **Web:** the Company settings screen at Team setup › Company, built with the design system (`specs/design-system.md`).

## Not in this story

- Billing, logo, address, creating companies from the app. For now, companies are created by the setup command in REQ-PLAT-003.
- Each team's and each person's own weekly off day (REQ-SETUP-002 and REQ-SETUP-003).
