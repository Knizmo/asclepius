# Known Limitations

A single place for the gaps recorded in earlier PRs and reviews. Say these plainly in the defense rather than overstating the implementation. Final update: 2026-12-25.

## Encryption (#6)

- **Partial field coverage.** Only the `Encrypted*` diagram fields are encrypted: `Patients.EncryptedNationalId`, `MedicalRecords.EncryptedDiagnosis`, `MedicalRecords.EncryptedPrescription`. `FullName` and `DateOfBirth` remain plaintext, so a database dump still reveals patient identity even though diagnoses are unreadable. Extending encryption would change the diagram contract.
- **At-rest only.** A stolen `.mdf`, backup or replica is protected; a compromised application process with database access receives plaintext after the EF converter runs.
- **No key rotation.** The `v1:` prefix leaves room for per-row rotation, but only one key (`Encryption:Key`) exists. Losing it makes ciphertext unrecoverable.
- **No blind index / searchable encryption.** Encrypted columns cannot be used in `WHERE`, `ORDER BY` or `LIKE`. Lookup uses `NationalIdHash`.
- **No decryption audit.** Access is audited (`VIEW_RECORD` / `EDIT_RECORD`), not each decrypt call.
- **Legacy rows.** Pre-#6 `PLAIN_PENDING_ENCRYPTION:` values do not decrypt; dev fix is drop + update + seed. No in-place re-encryption job.

## Audit (#7)

- **App-level append-only.** `AuditLogAppendOnlyInterceptor` blocks EF edits/deletes and only allows `IsScanned` / `ScannedAt`. `ExecuteUpdate`, `ExecuteDelete`, raw SQL and direct database access bypass it. Real tamper protection needs database permissions or a trigger.
- **Lost rows under failure.** `LogAsync` never throws; if the audit insert fails, the request continues and only an application log line remains.
- **Shared anonymous actor.** All anonymous / unknown-email events use the reserved account `00000000-0000-0000-0000-00000000a0a0`. The watchdog ignores it as a single behavioural entity; the admin account list hides it.
- **Expired cookies look like refusals.** A signed-in user whose cookie expired is written as `UNAUTHORIZED_ACCESS` under the anonymous actor, indistinguishable from a refusal.
- **Foreign-key edge.** `PatientIdAccessed` references `Patients`; a success response for a non-existent patient id fails to save its audit row (logged only).
- **IP address** is the direct connection address; behind a reverse proxy it needs forwarded-headers configuration.
- **Login rate limiting** is out of scope; anyone can generate `LOGIN_FAIL` rows by hammering the form.

## Identity and admin (#5, #11)

- **Two lock mechanisms.** Identity lockout (`LockoutEnd`) from failed passwords and watchdog suspension (`IsSecurityLocked`/`LockedAt`) are separate. Admin unlock clears both. Locking rotates the security stamp and cookies are revalidated every **10 seconds** (`SecurityStampValidatorOptions.ValidationInterval`), so an issued cookie can be used for up to that window.
- **No self-service registration.** Accounts come from the seeder or an administrator.
- **Alert resolution is tied to Unlock.** `/Admin/Accounts` Unlock marks the user's open alerts `IsResolved = true`, `Status = "Resolved"`; there is no separate Resolve button and no way to resolve an alert without unlocking the account. This is intentional for the demo so a repeated attack raises a fresh alert.
- **Admin cannot be locked from the dashboard or by the watchdog.** The signed-in admin and the reserved anonymous actor are protected; a different admin account could lock its peer.
- **Clinical link.** A patient login only sees a record when `Patient.LinkedUserId` is set. The seeder links `patient.01..03` to the three lowest unlinked synthetic rows; other accounts show an empty state.

## AI Watchdog (#9)

- **Synthetic fixtures only.** The 7/7 attacks and 0 false alarms were measured on synthetic data written by the team; thresholds are not tuned on noisy real traffic.
- **New-account protection.** `OFF_HOURS` and `NEW_IP_VOLUME` wait until 7 days after the user's first audit row; ML.NET also needs history. A brand-new account therefore gets less behavioural coverage.
- **Rules vs ML coverage.** Rules miss slow leaks; ML misses explicit refusals/export sprees. The combination is needed. A slow leak can become the new normal for ML.NET after several days.
- **Only `BULK_READ` and `EXPORT_SPREE` lock.** Other rules raise High/Medium alerts only. Admins receive alerts but are never locked.
- **No committed automated tests.** The spike runner lives outside the repo; verification is scripted against the SQL Server container and recorded in `docs/DEMO.md`.
- **Groq wording is optional and external.** Model name is a setting (`Watchdog:GroqModel`); key comes from `GROQ_API_KEY` and is never committed. `IHttpClientFactory` is used, with one retry and a 5 s timeout. If Groq is unavailable, the alert keeps the factual template.
- **History is bounded to 14 days** by `Watchdog:HistoryDays`; per-user ML.NET detectors are still refit each cycle (fine for the demo scale, not a production-scale optimisation).
- **Spike code still ships.** The `Services/AI/Spike/` detectors are used in production paths and the ML.NET packages remain in the publish output (~110 MB → ~389 MB); they were not removed after #9.
- **Alert → audit link is indirect.** `SecurityAlert` has no FK to `AuditLogs`; use `UserId` + the time window in `Reason` (documented in `docs/WATCHDOG.md`), not `DetectedAt` alone.

## DLP safe export (#10)

- **Counters are in memory.** `DownloadRateLimiter` restarts with the app and multiple instances would count separately.
- **Export scope.** Only a doctor's own patients, max 100 per export and 5 exports per hour; 429 returns a page message, not a JSON error. CSV and PDF contain masked name, national ID, birth year, blood type, record count, and no diagnosis/prescription. Patient id, blood type and record count stay visible.
- **Masked is not anonymous.** The patient number can be re-linked by anyone with database access.
- **PDF license.** QuestPDF Community license is free for learning projects; commercial use needs a license review.
- **Bulk export block audit.** A refused request writes `BULK_EXPORT_BLOCKED` with the requested count; three refused exports in one hour trigger the Critical `EXPORT_SPREE` watchdog rule.

## Attack simulation (#12)

- **Development only.** `AttackSimulationController` returns 404 outside Development; the button is rendered only in Development. It writes false activity under `dr.05`'s name.
- **Fixed target.** The simulation expects seeded `dr.05@asclepius.local`; if it is locked the page shows a clear error and writes nothing.
- **Writes AuditLogs directly.** Simulated rows use their own user/time/IP (`simulation`), bypassing `AuditLogService`; they are still normal `AuditLogs` rows and the append-only interceptor permits new inserts.
- **Auto-refresh.** After launch the overview reloads every 5 seconds while `?sim=1` remains in the URL; navigate away to stop.
- **Replay requires Unlock.** Unlock on `/Admin/Accounts` resolves the open alert; otherwise the watchdog suppresses a new alert for the same user while an equal/higher alert is open.

## Platform / verification

- SQL Server only. No SQLite fallback.
- No automated test project yet; final verification is scripted against the SQL Server container and recorded in `docs/DEMO.md` (ciphertext counts, RBAC matrix, attack → watchdog → lock → unlock → DLP export).
- `dotnet build --no-incremental` is clean (0 warnings, 0 errors) on `main`; local .NET 10 SDK/runtime is pinned via `global.json` and the README prerequisites.
- The design report PDF (#34) is updated last with final statuses; the progress report PDF (#39) is refreshed for submission.
