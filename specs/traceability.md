# Traceability

| Requirement | Title | Status | Issue | Tests |
|---|---|---|---|---|
| REQ-PLAT-001 | Foundation data: company, teams, pods, members, security groups | Database done (98 tests pass); API and screens to come | [#1](https://github.com/SunilPrasad/keystoneV2/issues/1) (sub-issues #2 to #5) | `tests/App.Api.Tests/Database`, `tests/App.Domain.Tests` |
| REQ-PLAT-002 | Design system: look and feel for every screen | Agreed; applied when the Angular app is created | (none yet) | Lint rules once the Angular app exists |
| REQ-PLAT-003 | Sign-in foundation: email and password, sessions, first Admin | API done (PR A); sign-in screen in PR B | [#8](https://github.com/SunilPrasad/keystoneV2/issues/8) | `tests/App.Api.Tests/Api/SignInTests.cs`, `EndpointPermissionTests.cs` |
| REQ-SETUP-001 | Company settings | Domain, database and API done (PR A); screen in PR B | [#9](https://github.com/SunilPrasad/keystoneV2/issues/9) | `tests/App.Domain.Tests/Settings`, `tests/App.Api.Tests/Api/CompanySettingsTests.cs` |
