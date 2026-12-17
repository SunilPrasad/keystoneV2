# Traceability

| Requirement | Title | Status | Issue | Tests |
|---|---|---|---|---|
| REQ-PLAT-001 | Foundation data: company, teams, pods, members, security groups | Database done (98 tests pass); API and screens to come | [#1](https://github.com/SunilPrasad/keystoneV2/issues/1) (sub-issues #2 to #5) | `tests/App.Api.Tests/Database`, `tests/App.Domain.Tests` |
| REQ-PLAT-002 | Design system: look and feel for every screen | Done: Spartan UI + Tailwind tokens in the Angular app | (none yet) | `npm run lint` (`scripts/check-design.mjs`), `src/app/shared/helm/utils/src/lib/hlm.spec.ts` |
| REQ-PLAT-003 | Sign-in foundation: email and password, sessions, first Admin | Done: API (PR A) and sign-in screen (PR B) | [#8](https://github.com/SunilPrasad/keystoneV2/issues/8) | `tests/App.Api.Tests/Api/SignInTests.cs`, `EndpointPermissionTests.cs`, `src/App.Web/src/app/core/*.spec.ts`, `features/sign-in/sign-in-page.spec.ts` |
| REQ-SETUP-001 | Company settings | Done: domain, database, API (PR A) and screen (PR B) | [#9](https://github.com/SunilPrasad/keystoneV2/issues/9) | `tests/App.Domain.Tests/Settings`, `tests/App.Api.Tests/Api/CompanySettingsTests.cs`, `src/App.Web/src/app/features/company/*.spec.ts` |
| REQ-SETUP-004 | Roles and access | Done: API and database (PR A, #39) and Roles screen (PR B, #40) | [#12](https://github.com/SunilPrasad/keystoneV2/issues/12) | `tests/App.Domain.Tests/Security/RoleRulesTests.cs`, `tests/App.Api.Tests/Api/RolesTests.cs`, `DealsTests.cs` (AC-9, AC-10), `SignInTests.cs` (AC-2), `src/App.Web/src/app/features/roles/*.spec.ts`, `core/layout/shell.spec.ts` (AC-8, AC-13) |
| REQ-SETUP-008 | Designations replace positions | In progress: API and database (PR A); screens to come (PR B) | [#38](https://github.com/SunilPrasad/keystoneV2/issues/38) | `tests/App.Api.Tests/Api/DesignationsTests.cs`, `MembersTests.cs`, `DealsTests.cs`, `TeamsTests.cs` (AC-5, AC-6), `tests/App.Api.Tests/Database/RosterRulesTests.cs` (AC-6) |
