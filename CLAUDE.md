# Project rules (always apply)

KeystoneV2 is a multi-tenant SaaS: several companies share one API and one PostgreSQL database, and the code calculates salaries and incentives. It is a from-scratch rebuild of the Sales Tracker app; phase 1 is the Rentals flow.

Use the `coding-standards` skill for every code, test, migration or UI change.

Non-negotiable:

1. Tenant and access come from the signed-in session plus the `members` table (this project's name for the skill's `memberships`). Never from the request body or URL. Sign-in is built into Keystone (REQ-PLAT-003): no Auth0 or other provider for now, so read the skill's Auth0 sections as "our own sign-in". Only `SignInService` touches the platform tables `logins` and `login_sessions`.
2. Tenant isolation is enforced twice: every tenant-owned table has `tenant_id`, an EF Core global query filter and one forced RLS tenant-isolation policy.
3. Permissions live in the API only. They come from the member's roles (`roles`, `role_permissions`, `role_members`), each permission with a scope: Own, Pod, Team or Company. Companies create their own roles; only the built-in Admin role manages them. Roles never affect pay, targets or any other calculation. Every endpoint declares a permission. 401 unauthenticated, 403 not permitted, 404 other tenant or not found. Never put role rules in SQL policies.
4. Business rules live in `App.Domain` as pure functions. Money is `decimal` / `numeric(14,2)`.
5. No hard-coded business values; they are tenant settings.
6. Ask before changing pay calculations, permissions, tenant isolation, schemas with data, or public API contracts.
7. Run `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test`, `npm run lint`, `npm test` before saying a task is done.
8. Every commit cites its requirement ID (`REQ-…`); update `/specs/traceability.md`.
9. Every screen and UI component follows `/specs/design-system.md` (Indigo accent, Inter, Spartan UI + Tailwind, phone first). Use the tokens, the Spartan components in `src/app/shared/helm/` and the shared components in `src/app/shared/ui/`. Never add PrimeNG (it needs a licence key from v22). Never write raw colours, font sizes or one-off styles, and don't wait to be asked.

10. Keep code small and found by feature, so a person can read it:
    - **API:** one folder per feature under `src/App.Api/Features`. The main `XxxEndpoints.cs` holds the routes and messages; each action lives in its own partial file (`XxxEndpoints.Read.cs`, `XxxEndpoints.Roster.cs`, ...). Shared per-request context and locks get their own files.
    - **Web:** one folder per feature under `src/app/features`. A page loads data and calls the API; each section of the screen is its own component that takes inputs and emits what the user did (for example `team-target-card`, `pod-targets-table`). Anything two features use goes in `src/app/shared/ui`.
    - Never copy a helper: put it once in `App.Domain` (for example `MonthKey.TryParse`), `App.Api/Platform`, or `shared/`.
    - As a guide, a file over about 250 lines is a sign to split it.

Specs live in `/specs`; the glossary is `/specs/glossary.md`.

Local tooling: .NET 10 SDK, EF Core 10 (`dotnet tool restore`, then `dotnet ef`). Database tests need either Docker (Testcontainers, engine API 1.44 or later) or a PostgreSQL 16+ superuser connection string in the `KEYSTONE_TEST_DB` environment variable. With an older Docker engine, start PostgreSQL yourself and use the variable:

```
docker run -d --name keystone-test-pg -e POSTGRES_PASSWORD=<local password> -p 55432:5432 postgres:16-alpine
KEYSTONE_TEST_DB="Host=localhost;Port=55432;Username=postgres;Password=<local password>;Database=postgres"
```

Running the API locally:

```
dotnet user-secrets --project src/App.Api set "ConnectionStrings:Keystone" "Host=localhost;Port=5432;Database=keystone;Username=app_user;Password=<local password>"
dotnet run --project src/App.Api --launch-profile https
```

If the API and the tests share one PostgreSQL server, give the API its own login that is a member of `app_user` (same rights, same RLS), because the tests reset `app_user`:
`create role keystone_dev_app login nobypassrls password '<local password>' in role app_user;`

Running the web app (proxies `/api` to the API at https://localhost:7144):

```
cd src/App.Web
npm install
npm start            # http://localhost:4200
npm run lint         # ESLint + Stylelint + design-system check
npm test
```

Creating a company and its first Admin (operator only, REQ-PLAT-003 AC-9), on a connection as `keystone_owner`:

```
KEYSTONE_SETUP_DB="<owner connection>" dotnet run --project tools/App.Setup -- --company "<name>" --admin-name "<name>" --admin-email <email>
```

