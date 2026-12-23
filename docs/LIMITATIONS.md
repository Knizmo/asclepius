# Known Limitations

A single place for the gaps recorded in earlier PRs and reviews. Say these plainly in the defense rather than overstating the implementation.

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
- **Shared anonymous actor.** All anonymous / unknown-email events use the reserved account `00000000-0000-0000-0000-00000000a0a0`. The watchdog (#9) must not treat it as one person; the admin account list hides it.
- **Expired cookies look like refusals.** A signed-in user whose cookie expired is written as `UNAUTHORIZED_ACCESS` under the anonymous actor, indistinguishable from a refusal.
- **Foreign-key edge.** `PatientIdAccessed` references `Patients`; a success response for a non-existent patient id fails to save its audit row (logged only).
- **IP address** is the direct connection address; behind a reverse proxy it needs forwarded-headers configuration.
- **Login rate limiting** is out of scope; anyone can generate `LOGIN_FAIL` rows by hammering the form.

## Identity and admin (#5, #11)

- **Two lock mechanisms.** Identity lockout (`LockoutEnd`) from failed passwords and watchdog suspension (`IsSecurityLocked`/`LockedAt`) are separate. Admin unlock clears both. Locking rotates the security stamp and revalidates cookies within one minute, but an already-issued cookie could be used until revalidation.
- **No self-service registration.** Accounts come from the seeder or an administrator.
- **No alert resolution UI.** `/Admin/Alerts` displays severity/status and links to the audit trail, but does not mark alerts resolved; `IsResolved` is read-only for now.
- **Simulator slot only.** `/Admin` reserves the panel for #12; the trigger is not implemented here.
- **Clinical link.** A patient login only sees a record when `Patient.LinkedUserId` is set. The seeder links `patient.01..03` to the three lowest unlinked synthetic rows; other accounts show an empty state.

## AI Watchdog prototype (#4, pending #9)

- Synthetic fixtures only; 0 false alarms on easy data does not prove behaviour on noisy traffic.
- ML.NET is blind for new accounts until history exists; rules are noisy for new accounts because the baseline is the first 7 days of the whole dataset.
- No committed automated tests; the spike runner lives outside the repo.
- Hard-coded Groq model name/payload must become settings in #9.
- `MlDetector` refits per user per metric; #9 needs a bounded window/cache.
- `AlertTextWriter` takes a raw `HttpClient`; #9 should use `IHttpClientFactory`.
- Publish size grows (~110 MB → ~389 MB) while the spike code and ML packages ship in Release; #9 replaces them.

## Current pipeline gaps (#9, #10, #12)

The full attack-to-alert-to-export demo is not yet complete:

- **#9** live watchdog cron/worker, auto-lock, actual `SecurityAlert` rows.
- **#10** PII-masked CSV/PDF export and bulk download rate limiting.
- **#12** "Simulate Bulk Data Theft" trigger wired into the admin slot.

## Platform

- SQL Server only. No SQLite fallback.
- No automated test project yet; verification is scripted against the SQL Server container and recorded in `docs/DEMO.md`.
