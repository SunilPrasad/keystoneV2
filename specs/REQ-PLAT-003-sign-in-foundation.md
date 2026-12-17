# REQ-PLAT-003 Sign-in foundation

Status: Draft, for review (15-Dec-2026)

## Purpose

Every screen needs to know who is signed in and which company they belong to. Keystone runs its own sign-in for now, with no external provider. This requirement covers the minimum: signing in with email and password, signing out, and creating a company's first Admin. Invitations, Google sign-in and the Active switch come in REQ-SETUP-005. Forgot password comes in REQ-SETUP-006.

## How it works

- A **login** is a person's sign-in identity: email, password hash and the member it belongs to. One email is one login and belongs to one company (decision on #8).
- Logins sit at **platform level**, not inside a company. At sign-in the company isn't known yet. This table is the "sign-in directory" agreed in Story 5. It holds only email, password hash, lockout data and the link to the member and company: no names, pay or other company data.
- Passwords are stored only as salted hashes, using ASP.NET Core Identity's standard hasher. The password itself is never stored or logged.
- After sign-in the browser holds a **secure session cookie**. The browser's scripts can't read it, it's sent only over HTTPS, and it's never sent to other websites. Every request finds the member and company from the cookie's login, never from anything the client sends.

## Acceptance criteria

| ID | Criterion |
|---|---|
| AC-1 | A member with a login signs in with email and password. Email is matched ignoring capitals and surrounding spaces. |
| AC-2 | A wrong password and an unknown email give the same message, "Email or password is incorrect.", so nobody can find out which emails have accounts. |
| AC-3 | After **5** wrong passwords in a row, the login is locked for **15 minutes** with "Too many attempts. Try again in 15 minutes." A successful sign-in resets the count. |
| AC-4 | A session ends after **7 days** without activity, and it survives closing the browser (changed from 8 hours on 2026-12-17). Using the app extends it. After that, the next request gets 401 and the app shows the sign-in page. |
| AC-5 | Signing out ends the session at once. The old cookie no longer works. |
| AC-6 | Every API call except sign-in returns **401** when not signed in. The member and company come only from the session, never from the request body, URL or headers. |
| AC-7 | Requests that change data must carry the anti-forgery header the app sends. Without it they're refused (cross-site request forgery protection). |
| AC-8 | Passwords must be at least **10** characters. Only a salted hash is stored, and passwords never appear in logs or the audit log. |
| AC-9 | A **setup command**, run by the operator and not available in the app, creates a company with its default settings, its five ready-made security groups and its first Admin, with email, name and password. The first Admin is in the Admin group and has no roster line. |
| AC-10 | Successful sign-ins, sign-outs and lockouts are written to the company's audit log. Failed attempts for unknown emails aren't written anywhere that belongs to a company. |
| AC-11 | The signed-in member's last sign-in time is saved on the member. |

## Assumptions

- The lockout numbers (5 attempts, 15 minutes) and the 8-hour session are product-wide security settings in configuration, not company settings.
- The web app and the API are served from the same address, which secure cookies need. When deploying to Azure, the Angular app is served by the API or behind the same domain.
- Two-step sign-in and "sign out everywhere" come later (#15 and the parked list on #8).

## Database

- New platform table `logins`: `id`, `email`, `normalized_email` (unique), `password_hash`, `failed_count`, `locked_until`, `tenant_id`, `member_id`, `created_at`. The pair `(tenant_id, member_id)` is unique and points at `members`.
- New platform table `login_sessions`: one row per signed-in browser (`id`, `login_id`, `created_at`, `last_seen_at`, `ended_at`). The cookie carries only the session id, so ending the row signs that browser out at once (AC-5).
- The API role may read, add and update `logins` and `login_sessions` (sign-in needs that before a company is known), but may not delete. The table has no company-isolation policy because it isn't company-owned. Every query against it goes through one sign-in service.
- `members.auth0_id` and its index are removed. `members.last_login_at` stays.
