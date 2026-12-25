# Demo Script & End-to-End Verification

Final status: 2026-12-25, after #35 (watchdog), #40 (DLP export) and #41 (attack simulator) were merged.

## 0. Prepare

### Linux / macOS — SQL Server container

```bash
# SQL Server 2025 Express container on localhost:14334
podman start asclepius-mssql-2025-express

# .NET 10 toolchain (user-local install if needed)
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"

# Optional: faster watchdog cycle for the live demo (default 60s)
export Watchdog__IntervalSeconds=10

# Optional: Groq alert wording. Without it alerts show the factual text only.
export GROQ_API_KEY="<your Groq API key>"

dotnet restore
dotnet ef database update
dotnet run -- --seed      # idempotent; links patient.01..03 on first run
dotnet run                # launch profile sets ASPNETCORE_ENVIRONMENT=Development
```

### Windows — SQL Server Express

1. Install SQL Server Express and SQL Server Management Studio (or use `sqlcmd`). Use the default instance `.\SQLEXPRESS`.
2. In `appsettings.Development.json` set both the connection string and the AES key (never commit the key):

Generate the AES key with PowerShell (OpenSSL is often not installed on Windows):

```powershell
$b = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
[Convert]::ToBase64String($b)
```

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost\\SQLEXPRESS;Database=AsclepiusDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "Encryption": {
    "Key": "<output of the PowerShell command above>"
  }
}
```

3. From the repository root (PowerShell):

```powershell
$env:Watchdog__IntervalSeconds = "10"   # optional faster cycle for the demo
$env:GROQ_API_KEY = "<your Groq API key>"   # optional; without it alerts keep the facts only
dotnet restore
dotnet ef database update
dotnet run -- --seed
dotnet run
```

The `dotnet run` launch profile sets the Development environment, which is required for seeding and for the attack-simulation button. If you run the binary directly, set `ASPNETCORE_ENVIRONMENT=Development` first.

Demo accounts (`Asclepius!Passw0rd123`): `admin@asclepius.local`, `dr.01@…local` … `dr.08@…local`, `patient.01@…local` … `patient.03@…local`.

## 1. Walkthrough of implemented features

| Step | Action | Expected |
| --- | --- | --- |
| 1 | Open `/` signed out | Public landing page, Log in button |
| 2 | Open `/Admin` signed out | `302` to login; one `UNAUTHORIZED_ACCESS` row under the anonymous actor |
| 3 | Log in as `admin@asclepius.local`, open `/Admin` | Security overview: stats, recent alerts, recent audit activity, **Attack simulation** panel |
| 4 | Open `/Admin/AuditLogs` | Table shows rows and filters by user, patient, action, UTC date; `IsScanned` shows Pending/Yes |
| 5 | Open `/Admin/Accounts`, lock `dr.04` | Status becomes Suspended; `ACCOUNT_LOCKED` audit row with admin actor and `dr.04` as target |
| 6 | Log in as `dr.04` | "This account is suspended by the security watchdog" |
| 7 | Back as admin, Unlock `dr.04` | Status Active; `ACCOUNT_UNLOCKED` row; open alerts for that user are marked Resolved; `dr.04` can sign in again |
| 8 | Log in as `dr.01`, open `/Doctor` | Only patients with `AssignedDoctorId = dr.01` (search + pagination) |
| 9 | Open assigned chart `/Doctor/Patient/9` | Decrypted diagnosis/prescription/national ID; `VIEW_RECORD` row for patient 9 |
| 10 | Open unassigned chart `/Doctor/Patient/1` | HTTP 403 page; `UNAUTHORIZED_ACCESS` row for patient 1 |
| 11 | Log in as `patient.01`, open `/Patient` | Redirects to `/Patient/1`; own record only |
| 12 | Open `/Patient/2` as `patient.01` | HTTP 403 page; `UNAUTHORIZED_ACCESS` row for patient 2 |
| 13 | Admin opens `/Doctor` or `/Export` | Redirected to `/Account/AccessDenied` (403 page) |
| 14 | Log in as `dr.01`, open `/Export` | Doctor-only safe export page with CSV/PDF buttons |

## 2. End-to-end attack demo

Run with `Watchdog__IntervalSeconds=10` for a quick live demo.

1. **Admin** signs in and opens `/Admin` (Overview).
2. Click **Simulate Bulk Data Theft** in the Attack simulation panel (Development only).
   - Writes `ATTACK_SIMULATION` (admin actor, `dr.05` target), 250 `VIEW_RECORD` rows over ~1 minute, and 3 `BULK_EXPORT_BLOCKED` rows, all with IP `simulation`.
   - The page redirects to `/Admin?sim=1` and refreshes every 5 seconds while you watch.
3. Within one watchdog cycle the **AI Watchdog** scans the unscanned rows, creates one Critical `BULK_READ` `SecurityAlert` for `dr.05`, sets `dr.05` `IsSecurityLocked = true`, `LockedAt = now`, rotates the security stamp, and writes `ACCOUNT_LOCKED` (anonymous actor, `dr.05` target).
4. **Admin views:**
   - `/Admin` and `/Admin/Alerts` show the Critical alert and reason.
   - `/Admin/Accounts` shows `dr.05@asclepius.local` as Suspended.
   - `/Admin/AuditLogs` shows the simulation rows, `ACCOUNT_LOCKED`, and the `ATTACK_SIMULATION` row (actor = admin, target = dr.05).
5. **Replay:** on `/Admin/Accounts` click **Unlock** for `dr.05`; open alerts are marked Resolved and `ACCOUNT_UNLOCKED` is written. Click the simulation again: a new alert and lock are created.
6. **DLP export:** sign in as `dr.01`, open `/Export`, download CSV or PDF with 3 patients.
   - CSV/PDF contain masked names (`N*** H***`), national IDs (`********09`), birth year only, blood type and record count; no diagnosis or prescription.
   - Audit rows: `SAFE_EXPORT` with 3 records affected.
7. **DLP block:** send **one** 250-patient request (or a sixth export in an hour) → HTTP 429, message on the page, and `BULK_EXPORT_BLOCKED` with 250 records. Do not send it three times: three refused exports in one hour trigger the Critical `EXPORT_SPREE` rule and lock `dr.01`, the account used for the demo.

### Verified on SQL Server 2025 container — 2026-12-25

- Simulation POST: `302 → /Admin?sim=1`; 254 audit rows written (1 `ATTACK_SIMULATION` + 250 `VIEW_RECORD` + 3 `BULK_EXPORT_BLOCKED`).
- Watchdog: Critical alert created; `dr.05` locked; `ACCOUNT_LOCKED` row with actor `00000000…` (anonymous) and target `dr.05`.
- `/Admin`, `/Admin/Alerts`, `/Admin/Accounts`: alert visible, `dr.05` shown Suspended.
- Unlock: `dr.05` active, alert `IsResolved = 1`, `Status = Resolved`, `ACCOUNT_UNLOCKED` row written.
- DLP export as `dr.01`: 3-patient CSV `200 text/csv`, masked rows (`9,N*** H***,********09,2014,A+,3`); 250-patient request `429`, page message, `BULK_EXPORT_BLOCKED` row.
- `dotnet build --no-incremental`: 0 warnings, 0 errors.

## 3. Raw database ciphertext check

Run against SQL Server and confirm every encrypted column contains `v1:` ciphertext with no legacy plaintext:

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

Verified 2026-12-25:

| Column | Total | Ciphertext (`v1:`) | Legacy plaintext |
| --- | ---: | ---: | ---: |
| `Patients.EncryptedNationalId` | 3200 | 3200 | 0 |
| `MedicalRecords.EncryptedDiagnosis` | 6442 | 6442 | 0 |
| `MedicalRecords.EncryptedPrescription` | 6442 | 6442 | 0 |

Live row check: the top `AuditLogs` after the attack showed `ACCOUNT_LOCKED` (anonymous actor, `dr.05` target), `BULK_EXPORT_BLOCKED` and `VIEW_RECORD` simulation rows with IP `simulation`.

## 4. RBAC matrix (verified 2026-12-25)

HTTP status codes; `302` means redirected to `/Identity/Account/Login` (anonymous) or `/Account/AccessDenied` (wrong role, page returns 403).

| Role | `/Admin` | `/Admin/AuditLogs` | `/Doctor` | `/Doctor/Patient/9` | `/Doctor/Patient/1` | `/Patient` | `/Patient/1` | `/Patient/2` | `/Export` |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| anon | 302 | 302 | 302 | 302 | 302 | 302 | 302 | 302 | 302 |
| admin | 200 | 200 | 302 | 302 | 302 | 302 | 302 | 302 | 302 |
| dr.01 | 302 | 302 | 200 | 200 | 403 | 302 | 302 | 302 | 200 |
| patient.01 | 302 | 302 | 302 | 302 | 302 | 302 | 200 | 403 | 302 |

`/Doctor/Patient/9` is assigned to `dr.01`; patient 1 is linked to `patient.01`.

## 5. Limitations

See [LIMITATIONS.md](LIMITATIONS.md) for the consolidated list to state during the defense.
