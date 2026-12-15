# Project rules (always apply)

KeystoneV2 is a multi-tenant SaaS: several companies share one API and one PostgreSQL database, and the code calculates salaries and incentives. It is a from-scratch rebuild of the Sales Tracker app; phase 1 is the Rentals flow.

Use the `coding-standards` skill for every code, test, migration or UI change.

Non-negotiable:

1. Tenant and access come from the Auth0 token plus the `members` table (this project's name for the skill's `memberships`). Never from the request body or URL.
2. Tenant isolation is enforced twice: every tenant-owned table has `tenant_id`, an EF Core global query filter and one forced RLS tenant-isolation policy.
3. Permissions live in the API only. They come from the member's security groups (`security_groups`, `security_group_permissions`, `security_group_members`), each permission with a scope: Own, Pod, Team or Company. Every endpoint declares a permission. 401 unauthenticated, 403 not permitted, 404 other tenant or not found. Never put role rules in SQL policies.
4. Business rules live in `App.Domain` as pure functions. Money is `decimal` / `numeric(14,2)`.
5. No hard-coded business values; they are tenant settings.
6. Ask before changing pay calculations, permissions, tenant isolation, schemas with data, or public API contracts.
7. Run `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test`, `npm run lint`, `npm test` before saying a task is done.
8. Every commit cites its requirement ID (`REQ-…`); update `/specs/traceability.md`.
9. Every screen and UI component follows `/specs/design-system.md` (Indigo accent, Inter, PrimeNG + Tailwind, phone first). Use the tokens and the shared components in `src/app/shared/ui/`. Never write raw colours, font sizes or one-off styles, and don't wait to be asked.

Specs live in `/specs`; the glossary is `/specs/glossary.md`.

Local tooling: .NET 10 SDK, EF Core 10 (`dotnet tool restore`, then `dotnet ef`). Database tests need either Docker (Testcontainers, engine API 1.44 or later) or a PostgreSQL 16+ superuser connection string in the `KEYSTONE_TEST_DB` environment variable. With an older Docker engine, start PostgreSQL yourself and use the variable:

```
docker run -d --name keystone-test-pg -e POSTGRES_PASSWORD=<local password> -p 55432:5432 postgres:16-alpine
KEYSTONE_TEST_DB="Host=localhost;Port=55432;Username=postgres;Password=<local password>;Database=postgres"
```
