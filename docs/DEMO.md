# Demo Script & End-to-End Verification

Status as of 2026-12-23. Steps marked **pending** depend on issues that are not merged yet (#9 live watchdog, #10 DLP export, #12 attack simulator).

## 0. Prepare

```bash
# SQL Server container (SQL Server 2025 Express, localhost:14334)
podman start asclepius-mssql-2025-express

# .NET 10 toolchain (user-local install)
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"

# appsettings.Development.json holds ConnectionStrings:DefaultConnection and Encryption:Key
dotnet restore
dotnet ef database update
dotnet run -- --seed      # idempotent; links patient.01..03 on first run
dotnet run
```

Demo accounts (`Asclepius!Passw0rd123`): `admin@asclepius.local`, `dr.01@…local` … `dr.08@…local`, `patient.01@…local` … `patient.03@…local`.

## 1. Implemented walkthrough

| Step | Action | Expected |
| --- | --- | --- |
| 1 | Open `/` signed out | Public landing page, Log in button |
| 2 | Open `/Admin` signed out | `302` to login; one `UNAUTHORIZED_ACCESS` row under the anonymous actor |
| 3 | Log in as `admin@asclepius.local`, open `/Admin` | Security overview: 0 alerts initially, audit count, locked accounts, recent audit table, attack-simulator placeholder panel |
| 4 | Open `/Admin/AuditLogs` | Table filtered by user, patient, action, UTC date; `IsScanned` shows Pending |
| 5 | Open `/Admin/Accounts`, lock `dr.04` | Status changes to Suspended; `ACCOUNT_LOCKED` audit row with admin as actor, `dr.04` as target |
| 6 | Log in as `dr.04` | "This account is suspended by the security watchdog" |
| 7 | Back as admin, Unlock `dr.04` | Status Active; `ACCOUNT_UNLOCKED` row; `dr.04` can sign in again |
| 8 | Log in as `dr.01`, open `/Doctor` | Only patients with `AssignedDoctorId = dr.01` (search + pagination) |
| 9 | Open an assigned chart `/Doctor/Patient/9` | Decrypted diagnosis/prescription/national ID; `VIEW_RECORD` row for patient 9 |
| 10 | Open an unassigned chart `/Doctor/Patient/1` | HTTP 403 page; `UNAUTHORIZED_ACCESS` row for patient 1 |
| 11 | Log in as `patient.01`, open `/Patient` | Redirects to `/Patient/1`; own record only |
| 12 | Open `/Patient/2` as `patient.01` | HTTP 403 page; `UNAUTHORIZED_ACCESS` row for patient 2 |
| 13 | Admin opens `/Doctor` | Redirected to `/Account/AccessDenied` (403 page) |

## 2. Raw database ciphertext check

Expected result against SQL Server:

```sql
SELECT 'Patients.EncryptedNationalId' AS ColumnName, COUNT(*) AS Total,
       SUM(CASE WHEN EncryptedNationalId LIKE 'v1:%' THEN 1 ELSE 0 END) AS Ciphertext,
       SUM(CASE WHEN EncryptedNationalId LIKE 'PLAIN_PENDING%' THEN 1 ELSE 0 END) AS Legacy
FROM Patients
UNION ALL
SELECT 'MedicalRecords.EncryptedDiagnosis', COUNT(*),
       SUM(CASE WHEN EncryptedDiagnosis LIKE 'v1:%' THEN 1 ELSE 0 END),
       SUM(CASE WHEN EncryptedDiagnosis LIKE 'PLAIN_PENDING%' THEN 1 ELSE 0 END)
FROM MedicalRecords
UNION ALL
SELECT 'MedicalRecords.EncryptedPrescription', COUNT(*),
       SUM(CASE WHEN EncryptedPrescription LIKE 'v1:%' THEN 1 ELSE 0 END),
       SUM(CASE WHEN EncryptedPrescription LIKE 'PLAIN_PENDING%' THEN 1 ELSE 0 END)
FROM MedicalRecords;
```

Verified 2026-12-23:

| Column | Total | Ciphertext (`v1:`) | Legacy plaintext |
| --- | ---: | ---: | ---: |
| `Patients.EncryptedNationalId` | 3200 | 3200 | 0 |
| `MedicalRecords.EncryptedDiagnosis` | 6442 | 6442 | 0 |
| `MedicalRecords.EncryptedPrescription` | 6442 | 6442 | 0 |

## 3. RBAC matrix (verified 2026-12-23)

HTTP status codes; `302` means redirected to `/Identity/Account/Login` (anonymous) or `/Account/AccessDenied` (wrong role, page returns 403).

| Role | `/Admin` | `/Admin/AuditLogs` | `/Doctor` | `/Doctor/Patient/9` | `/Doctor/Patient/1` | `/Patient` | `/Patient/1` | `/Patient/2` |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| anon | 302 | 302 | 302 | 302 | 302 | 302 | 302 | 302 |
| admin | 200 | 200 | 302 | 302 | 302 | 302 | 302 | 302 |
| dr.01 | 302 | 302 | 200 | 200 | 403 | 302 | 302 | 302 |
| patient.01 | 302 | 302 | 302 | 302 | 302 | 302 | 200 | 403 |

`/Doctor/Patient/9` is assigned to `dr.01`; patient 1 is linked to `patient.01`.

## 4. Pending end-to-end attack demo (blocked)

These steps complete the #13 acceptance flow once the remaining issues land:

1. **#12** admin clicks "Simulate Bulk Data Theft" in `/Admin` → rapid bulk reads/exports.
2. **#9** AI Watchdog scans unscanned `AuditLogs` (`IsScanned = 0`), raises a `SecurityAlert`, sets `IsSecurityLocked = true` + `LockedAt`.
3. **#11** already renders the alert and locked badge on `/Admin` and `/Admin/Alerts`; the account appears Suspended on `/Admin/Accounts`.
4. **#10** DLP export masks PII and enforces rate limiting; `BULK_EXPORT_BLOCKED` / `SAFE_EXPORT` rows appear in the audit table.

Until then, `/Admin/Alerts` shows its empty state and the simulator slot is a placeholder.
