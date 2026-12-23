# Security: Identity, Roles & Authorization

What #5 (W2-01) put in place. Schema for these tables comes from the `InitialCreate` migration in #2 — this issue changed **no** model, so there is no new migration.

## Roles

Three roles, defined once in `Services/Security/Roles.cs` and seeded by `Data/DbSeeder.cs`:

| Role | Who | Demo account (local only) |
| --- | --- | --- |
| `Admin` | Security admin, merge manager | `admin@asclepius.local` |
| `Doctor` | Clinician, sees assigned patients | `dr.01@asclepius.local` … `dr.08@asclepius.local` |
| `Patient` | Sees own record only | `patient.01@asclepius.local` … `patient.03@asclepius.local` |

Password for all seeded accounts: `Asclepius!Passw0rd123`. These exist only in a development database; the seeder never runs in Production (`Program.cs` gates on `IsDevelopment()` or an explicit `--seed`).

`ApplicationUser.Role` mirrors the Identity role as a plain string (it is in the class diagram), while authorization uses Identity roles via `User.IsInRole`. The seeder writes both, so they cannot drift.

## Policies

Defined in `Services/Security/Policies.cs`, referenced by controllers instead of raw role strings:

| Policy | Rule | Used by |
| --- | --- | --- |
| `AdminOnly` | role `Admin` | `AdminController` (placeholder; #11 builds the dashboard) |
| `DoctorOnly` | role `Doctor` | reserved for #8 |
| `PatientOnly` | role `Patient` | reserved for #8 |
| `ClinicalStaff` | role `Admin` or `Doctor` | reserved for #8 |
| `AuthenticatedUser` | any signed-in user | `AccountController.Profile` |

**Secure by default:** `options.FallbackPolicy = RequireAuthenticatedUser`. Any endpoint without explicit authorization metadata needs a signed-in user. Public pages must opt out with `[AllowAnonymous]` — currently only `HomeController` (Index/Privacy/Error), `AccountController.AccessDenied`, and the Identity UI pages. Static files from `MapStaticAssets()` are marked `.AllowAnonymous()` in `Program.cs`; without it an anonymous visitor's login page loses its CSS and JS, and each file would add an `UNAUTHORIZED_ACCESS` audit row (#7).

## Identity hardening (`Program.cs`)

| Setting | Value |
| --- | --- |
| Password length | 12 |
| Password classes | upper + lower + digit + non-alphanumeric, 6 unique chars |
| Lockout | 5 failed attempts, 15 minute cooldown, applies to new users |
| Unique email | required |
| Auth cookie | `Asclepius.Auth`, `HttpOnly`, `SameSite=Lax`, 30 min sliding expiration |

### Custom login page

`Areas/Identity/Pages/Account/Login.cshtml(.cs)` overrides the packaged Identity UI login page, because that page calls `PasswordSignInAsync(..., lockoutOnFailure: false)` — which means failed passwords never increment `AccessFailedCount` and the lockout policy above would be dead configuration. Verified: five wrong passwords now set `LockoutEnd`, and the correct password is refused for the cooldown window.

## Two different "locks"

Do not confuse them:

| | Identity lockout | Watchdog suspension |
| --- | --- | --- |
| Column | `AspNetUsers.LockoutEnd` | `AspNetUsers.IsSecurityLocked` / `LockedAt` |
| Trigger | 5 failed passwords | anomaly score, set by the AI watchdog (#9) |
| Enforced by | `UserManager` / `SignInManager` | `Services/Security/AsclepiusSignInManager.CanSignInAsync` |
| Message on login | "Too many failed attempts…" | "suspended by the security watchdog" |

A suspended account is refused before the password is even checked, and the audit log records the attempt.

## Unauthorized access

- Anonymous request to a protected page → `302` to `/Identity/Account/Login?returnUrl=…`.
- Signed-in user without the role → cookie handler redirects to `/Account/AccessDenied`, which returns **HTTP 403** and shows the current role.
- Each denial is written to the application log as `UNAUTHORIZED_ACCESS <path> by <user> (<role>)`. Since #7 it is also written to `AuditLogs` as an `UNAUTHORIZED_ACCESS` row; anonymous visitors are filed under the reserved anonymous account. See [AUDIT.md](AUDIT.md).

## Verifying quickly

```bash
curl -s -o /dev/null -w '%{http_code} %{redirect_url}\n' http://localhost:5080/Admin
# anonymous: 302 -> /Identity/Account/Login?returnUrl=%2FAdmin
```

Signed in:

| Account | `/Admin` | `/Account/Profile` |
| --- | --- | --- |
| admin | 200 | 200, role `Admin` |
| dr.01 | 302 → AccessDenied (403) | 200, role `Doctor` |
| patient.01 | 302 → AccessDenied (403) | 200, role `Patient` |

## Encrypted columns (#6)

Diagnosis, prescription and national id are encrypted at rest with AES-256-GCM through an EF value
converter — details in [ENCRYPTION.md](ENCRYPTION.md). Access control still decides *who* may load a
row; the encryption protects a stolen database file or backup.

## Admin security dashboard (#11)

Admin-only routes (`AdminOnly` policy) under `/Admin`:

| Route | Purpose |
| --- | --- |
| `/Admin` | Counts, recent alerts, recent audit activity, attack-simulator slot for #12 |
| `/Admin/Alerts` | Alert feed with severity/status filter and audit-trail links |
| `/Admin/AuditLogs` | Audit table filtered by user, patient, action, and UTC date |
| `/Admin/Accounts` | Account list with Lock / Unlock |

**Lock semantics.** Locking sets `IsSecurityLocked = true`, `LockedAt = now`, `LockoutEnd` far future, and rotates the security stamp so existing cookies are revalidated promptly (`SecurityStampValidatorOptions.ValidationInterval`). Unlock clears all of those, resets the failed-attempt count, and marks the user's open `SecurityAlerts` resolved (`IsResolved = true`, `Status = "Resolved"`) so a later attack can raise a fresh alert. Both actions write `ACCOUNT_LOCKED` / `ACCOUNT_UNLOCKED` to `AuditLogs` with the admin as `UserId` and the affected account as `TargetUserId`. The reserved anonymous audit actor and the signed-in admin cannot be locked or modified from this screen.

## What #5 does not cover

- Audit persistence for denied access — done in #7, see [AUDIT.md](AUDIT.md).
- Role-specific views — #8 (clinical) and #11 (admin).
- Setting `IsSecurityLocked` automatically — #9. The enforcement side is already live.
- Self-service registration: the app has no register UI wired for patients; accounts come from the seeder or an admin.
