# Asclepius — EF Core Schema (W1-02)

Frozen schema for Week 1. Generated as `InitialCreate` migration (`20261209103342_InitialCreate`) and applied to SQLite (`Data Source=app.db`). Database files are local-only and gitignored.

**1-to-1 alignment** with `docs/diagrams/classes_diagram.puml` is preserved for all diagram fields. Issue #2 also requires a SecurityAlert status and a linkable audit/user context; those are satisfied by `Status` and the explicit `TargetUserId` FK (diagram fields unchanged).

## Identity / Users

### `AspNetUsers` (`ApplicationUser : IdentityUser<Guid>`)

| Column | Type (SQLite) | Null | Notes |
| --- | --- | --- | --- |
| `Id` | TEXT (Guid) | No | PK. Diagram: `Guid Id`. |
| `FullName` | TEXT(200) | No | Diagram field. |
| `Role` | TEXT(50) | No | Diagram field. Mirrors RBAC role label; authoritative roles via Identity roles in W2-01. |
| `IsSecurityLocked` | INTEGER(bool) | No | Diagram field. Watchdog sets true on high risk. |
| `LockedAt` | TEXT(DateTime) | Yes | Diagram field. |
| + Identity columns |  |  | `UserName`, `Email`, `PasswordHash`, lockout, etc. |

Indexes: Identity defaults (`UserNameIndex` unique, `EmailIndex`).

## Domain Tables

### `Patients` (`Patient`)

| Column | Type (SQLite) | Null | Notes |
| --- | --- | --- | --- |
| `Id` | INTEGER | No | PK, autoincrement. |
| `NationalIdHash` | TEXT(128) | No | Diagram field. Searchable hash. |
| `EncryptedNationalId` | TEXT | No | Diagram field. Ciphertext. |
| `FullName` | TEXT(200) | No | |
| `DateOfBirth` | TEXT(DateTime) | No | |
| `BloodType` | TEXT(10) | No | |
| `AssignedDoctorId` | TEXT(Guid) | No | FK -> `AspNetUsers.Id`. |

Relationships:
- `Patient.AssignedDoctorId` -> `AspNetUsers.Id` (`ApplicationUser.AssignedPatients`), **Restrict**.

Indexes:
- `IX_Patients_AssignedDoctorId`
- `IX_Patients_NationalIdHash` (unique)

### `MedicalRecords` (`MedicalRecord`)

| Column | Type (SQLite) | Null | Notes |
| --- | --- | --- | --- |
| `Id` | INTEGER | No | PK, autoincrement. |
| `PatientId` | INTEGER | No | FK -> `Patients.Id`. |
| `DoctorId` | TEXT(Guid) | No | FK -> `AspNetUsers.Id`. |
| `EncryptedDiagnosis` | TEXT | No | Ciphertext only. |
| `EncryptedPrescription` | TEXT | No | Ciphertext only. |
| `CreatedAt` | TEXT(DateTime) | No | |

Relationships:
- `MedicalRecord.PatientId` -> `Patients.Id` (`Patient.MedicalRecords`), **Restrict**.
- `MedicalRecord.DoctorId` -> `AspNetUsers.Id`, **Restrict**.

Indexes:
- `IX_MedicalRecords_PatientId`
- `IX_MedicalRecords_DoctorId`
- `IX_MedicalRecords_CreatedAt`

### `AuditLogs` (`AuditLog`)

| Column | Type (SQLite) | Null | Notes |
| --- | --- | --- | --- |
| `Id` | INTEGER(long) | No | PK, autoincrement. |
| `UserId` | TEXT(Guid) | No | FK -> `AspNetUsers.Id`. |
| `PatientIdAccessed` | INTEGER | Yes | FK -> `Patients.Id` (null for bulk/non-patient actions). |
| `ActionType` | TEXT(100) | No | Diagram values: `VIEW_RECORD`, `EDIT_RECORD`, `SAFE_EXPORT`, `BULK_EXPORT`, `BULK_EXPORT_BLOCKED`, `LOGIN_FAIL`, `UNAUTHORIZED_ACCESS`. |
| `IpAddress` | TEXT(64) | No | |
| `Timestamp` | TEXT(DateTime) | No | |
| `RecordsAffectedCount` | INTEGER | No | |

Relationships:
- `AuditLog.UserId` -> `AspNetUsers.Id` (`ApplicationUser.AuditLogs`), **Restrict**.
- `AuditLog.PatientIdAccessed` -> `Patients.Id` (optional), **Restrict**.

Indexes:
- `IX_AuditLogs_UserId`
- `IX_AuditLogs_PatientIdAccessed`
- `IX_AuditLogs_ActionType`
- `IX_AuditLogs_Timestamp`

### `SecurityAlerts` (`SecurityAlert`)

| Column | Type (SQLite) | Null | Notes |
| --- | --- | --- | --- |
| `Id` | INTEGER | No | PK, autoincrement. |
| `TargetUserId` | TEXT(Guid) | No | FK -> `AspNetUsers.Id`. |
| `Severity` | TEXT(50) | No | e.g. Low/Medium/High/Critical. |
| `Reason` | TEXT(500) | No | Plain-English reason. |
| `AnomalyScore` | REAL(double) | No | 0..1 score from watchdog. |
| `IsResolved` | INTEGER(bool) | No | |
| `DetectedAt` | TEXT(DateTime) | No | |
| `Status` | TEXT(30) | No | Issue #2 acceptance field; default `Open`. |

Relationships:
- `SecurityAlert.TargetUserId` -> `AspNetUsers.Id` (`ApplicationUser.SecurityAlerts`), **Restrict**.

Indexes:
- `IX_SecurityAlerts_TargetUserId`
- `IX_SecurityAlerts_IsResolved`
- `IX_SecurityAlerts_DetectedAt`
- `IX_SecurityAlerts_Severity`

## Cascade / Delete Rules

All domain FKs use `DeleteBehavior.Restrict` to prevent accidental data loss and avoid multiple cascade paths through `AspNetUsers`. Identity's own join tables keep default cascades from the Identity model.

## Diagram Alignment Summary

| Diagram source | Schema mapping |
| --- | --- |
| `class-diagram.puml` | Every class/property name and type reflected in models (Guids used for Identity-backed IDs). |
| `activity-doctor-backend.puml` | Supports `VIEW_RECORD`/`EDIT_RECORD`/`SAFE_EXPORT`/`BULK_EXPORT_BLOCKED`/`LOGIN_FAIL`/`UNAUTHORIZED_ACCESS` audit actions and `IsSecurityLocked` check. |
| `activity-ai-watchdog.puml` | Supports anomaly scan fields (`Timestamp`, `UserId`, counts), `SecurityAlert` insert, and `IsSecurityLocked`/`LockedAt` update. |
| `sequence-diagram.puml` | Supports bulk export audit (`BULK_EXPORT`, `RecordsAffectedCount`), alert creation, and user lock. |
| `use-case.puml` | Supports RBAC users, audit logging include, watchdog analyze/auto-lock extend, admin alert review. |
