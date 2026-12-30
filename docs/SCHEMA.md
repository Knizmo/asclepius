# Asclepius — EF Core Schema (SQL Server)

Frozen schema for Week 1, extended in Week 2 (`AddAuditLogScannedMarker` adds the watchdog scan marker). Generated from the `InitialCreate` migration and targeted at **SQL Server** (`UseSqlServer`). Database is local/dev per developer (LocalDB / SQL Server / Docker); connection string lives in `appsettings.Development.json` (gitignored).

**1-to-1 alignment** with `docs/diagrams/classes_diagram.puml` is preserved for all diagram fields. Issue #2 also requires a SecurityAlert status and a linkable audit/user context; those are satisfied by `Status` and the explicit `TargetUserId` FK (diagram fields unchanged).

## Identity / Users

### `AspNetUsers` (`ApplicationUser : IdentityUser<Guid>`)

| Column | SQL Server type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | uniqueidentifier | No | PK. Diagram: `Guid Id`. |
| `FullName` | nvarchar(200) | No | Diagram field. |
| `Role` | nvarchar(50) | No | Diagram field. Mirrors RBAC role label; authoritative roles via Identity roles in W2-01. |
| `IsSecurityLocked` | bit | No | Diagram field. Watchdog sets true on high risk. |
| `LockedAt` | datetime2 | Yes | Diagram field. |
| + Identity columns | nvarchar/datetimeoffset/bit/int |  | `UserName`, `Email`, `PasswordHash`, lockout, etc. |

Indexes: Identity defaults (`UserNameIndex` unique filtered, `EmailIndex`).

## Domain Tables

### `Patients` (`Patient`)

| Column | SQL Server type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | int (identity) | No | PK. |
| `NationalIdHash` | nvarchar(128) | No | Diagram field. Searchable hash. |
| `EncryptedNationalId` | nvarchar(max) | No | Diagram field. Ciphertext `v1:base64(...)` (#6), decrypted by the EF value converter. |
| `FullName` | nvarchar(200) | No | |
| `DateOfBirth` | datetime2 | No | |
| `BloodType` | nvarchar(10) | No | |
| `AssignedDoctorId` | uniqueidentifier | No | FK -> `AspNetUsers.Id`. |
| `LinkedUserId` | uniqueidentifier | Yes | Optional FK -> `AspNetUsers.Id` for a patient portal login (#8); unique when set. |

Relationships:
- `Patient.AssignedDoctorId` -> `AspNetUsers.Id` (`ApplicationUser.AssignedPatients`), **Restrict**.
- `Patient.LinkedUserId` -> `AspNetUsers.Id` (optional, one-to-one), **Restrict**.

Indexes:
- `IX_Patients_AssignedDoctorId`
- `IX_Patients_NationalIdHash` (unique)
- `IX_Patients_LinkedUserId` (unique, filtered `[LinkedUserId] IS NOT NULL`)

### `MedicalRecords` (`MedicalRecord`)

| Column | SQL Server type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | int (identity) | No | PK. |
| `PatientId` | int | No | FK -> `Patients.Id`. |
| `DoctorId` | uniqueidentifier | No | FK -> `AspNetUsers.Id`. |
| `EncryptedDiagnosis` | nvarchar(max) | No | Ciphertext only, AES-256-GCM (#6). |
| `EncryptedPrescription` | nvarchar(max) | No | Ciphertext only, AES-256-GCM (#6). |
| `CreatedAt` | datetime2 | No | |

Relationships:
- `MedicalRecord.PatientId` -> `Patients.Id` (`Patient.MedicalRecords`), **Restrict**.
- `MedicalRecord.DoctorId` -> `AspNetUsers.Id`, **Restrict**.

Indexes:
- `IX_MedicalRecords_PatientId`
- `IX_MedicalRecords_DoctorId`
- `IX_MedicalRecords_CreatedAt`

### `AuditLogs` (`AuditLog`)

| Column | SQL Server type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | bigint (identity) | No | PK. |
| `UserId` | uniqueidentifier | No | FK -> `AspNetUsers.Id` (the actor). |
| `TargetUserId` | uniqueidentifier | Yes | FK -> `AspNetUsers.Id` (the affected account for admin actions such as `ACCOUNT_LOCKED`/`ACCOUNT_UNLOCKED`; #11). |
| `PatientIdAccessed` | int | Yes | FK -> `Patients.Id` (null for bulk/non-patient actions). |
| `ActionType` | nvarchar(100) | No | Diagram values: `VIEW_RECORD`, `EDIT_RECORD`, `SAFE_EXPORT`, `BULK_EXPORT`, `BULK_EXPORT_BLOCKED`, `LOGIN_FAIL`, `UNAUTHORIZED_ACCESS`; admin actions added in #11: `ACCOUNT_LOCKED`, `ACCOUNT_UNLOCKED`; demo action added in #12: `ATTACK_SIMULATION`. |
| `IpAddress` | nvarchar(64) | No | |
| `Timestamp` | datetime2 | No | |
| `RecordsAffectedCount` | int | No | |
| `IsScanned` | bit | No | Watchdog marker, default `false` (migration `AddAuditLogScannedMarker`). Only the watchdog writes it; request handling never does. |
| `ScannedAt` | datetime2 | Yes | When the watchdog last evaluated the row (detection latency). |

Relationships:
- `AuditLog.UserId` -> `AspNetUsers.Id` (`ApplicationUser.AuditLogs`), **Restrict**.
- `AuditLog.TargetUserId` -> `AspNetUsers.Id` (optional, admin action target), **Restrict**.
- `AuditLog.PatientIdAccessed` -> `Patients.Id` (optional), **Restrict**.

Indexes:
- `IX_AuditLogs_UserId`
- `IX_AuditLogs_TargetUserId`
- `IX_AuditLogs_PatientIdAccessed`
- `IX_AuditLogs_ActionType`
- `IX_AuditLogs_Timestamp`
- `IX_AuditLogs_IsScanned` — makes `WHERE IsScanned = 0` cheap for the watchdog cycle

The watchdog cycle is: `SELECT ... WHERE IsScanned = 0` -> score -> raise any `SecurityAlerts` -> `UPDATE ... SET IsScanned = 1, ScannedAt = now`. A marker is used instead of a "last 5 minutes" window so a delayed or restarted cycle cannot skip rows.

### `SecurityAlerts` (`SecurityAlert`)

| Column | SQL Server type | Null | Notes |
| --- | --- | --- | --- |
| `Id` | int (identity) | No | PK. |
| `TargetUserId` | uniqueidentifier | No | FK -> `AspNetUsers.Id`. |
| `Severity` | nvarchar(50) | No | e.g. Low/Medium/High/Critical. |
| `Reason` | nvarchar(500) | No | Plain-English reason. |
| `AnomalyScore` | float | No | 0..1 score from watchdog. |
| `IsResolved` | bit | No | |
| `DetectedAt` | datetime2 | No | |
| `Status` | nvarchar(30) | No | Issue #2 acceptance field; default `Open`. |

Relationships:
- `SecurityAlert.TargetUserId` -> `AspNetUsers.Id` (`ApplicationUser.SecurityAlerts`), **Restrict**.

Indexes:
- `IX_SecurityAlerts_TargetUserId`
- `IX_SecurityAlerts_IsResolved`
- `IX_SecurityAlerts_DetectedAt`
- `IX_SecurityAlerts_Severity`

## Cascade / Delete Rules

All domain FKs use `DeleteBehavior.Restrict` to prevent accidental data loss and avoid multiple cascade paths through `AspNetUsers`. Identity's own join tables keep default Identity cascades.

## Synthetic Seed (W1-03)

- Seeder: `Data/DbSeeder.cs` (Bogus), deterministic `Randomizer.Seed = 42`.
- Idempotent: exits early when `Patients` already has rows; users/roles checked individually.
- SQL Server only.
- Generated volume (verified): 3,200 `Patients`, 6,442 `MedicalRecords`, 220 `AuditLogs`, 9 `AspNetUsers` (1 admin + 8 doctors), 3 roles.
- Synthetic markers: patient names prefixed `[SYNTHETIC]`, national IDs `SYN-000001`..`SYN-003200` (hash stored in `NationalIdHash`, placeholder ciphertext in `EncryptedNationalId`).
- Medical fields stored as `PLAIN_PENDING_ENCRYPTION:*` placeholders until `[W2-02]`.

## Diagram Alignment Summary

| Diagram source | Schema mapping |
| --- | --- |
| `classes_diagram.puml` | Every class/property name and type reflected in models (Guids used for Identity-backed IDs). |
| `activity_doctor_backend_diagram.puml` | Supports the `LOGIN_FAIL`/`UNAUTHORIZED_ACCESS`/`VIEW_RECORD` audit actions, plus the `IsSecurityLocked` and `AssignedDoctorId` checks. |
| `activity_export_diagram.puml` | Supports the `BULK_EXPORT_BLOCKED`/`SAFE_EXPORT` audit actions with `RecordsAffectedCount`; only the doctor's own patients (`AssignedDoctorId`) are exported. |
| `activity_ai_watchdog_diagram.puml` | Supports anomaly scan fields (`Timestamp`, `UserId`, counts, `IsScanned`/`ScannedAt` marker), `SecurityAlert` insert, and `IsSecurityLocked`/`LockedAt` update. |
| `sequence_diagram.puml` | Supports the blocked bulk export audit (`BULK_EXPORT_BLOCKED`, `RecordsAffectedCount`), the watchdog's `IsScanned = 0` scan + mark, alert creation, and user lock. |
| `use_case_diagram.puml` | Supports RBAC users, audit logging include, watchdog analyze/auto-lock extend, admin alert review. |
| `database_diagram.puml` | The five main tables with their columns, SQL Server types, primary keys and foreign keys. One line links two tables even when there are two foreign keys (`Patients`: `AssignedDoctorId` and `LinkedUserId`; `AuditLogs`: `UserId` and `TargetUserId`). |
