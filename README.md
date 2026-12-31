<picture>
  <source media="(prefers-color-scheme: dark)" srcset="wwwroot/img/logo-dark.png">
  <img src="wwwroot/img/logo.png" alt="Asclepius" width="360">
</picture>

# Asclepius

ASP.NET Core MVC medical records portal (1-month MVP) focused on auditability, field-level encryption, AI watchdog alerting, and DLP-safe exports.

## Repo rules

[AGENTS.md](AGENTS.md) records the working rules for this repository — read it before opening a branch.
Short version: **Yushi5058 is the merge manager; every PR into `main` is reviewed and merged by Yushi5058,
and only Yushi5058 runs `dotnet ef migrations add`.**

## Docs

- [Project Overview](docs/OVERVIEW.md)
- [Proposed Structure](docs/STRUCTURE.md)
- [Team Workflow](docs/WORKFLOW.md)
- [Database Schema](docs/SCHEMA.md)
- [Database Setup & Migrations](docs/DATABASE.md)
- [Security: Roles & Authorization](docs/SECURITY.md)
- [Column Encryption](docs/ENCRYPTION.md)
- [Safe Export (DLP)](docs/DLP.md)
- [Audit Logging](docs/AUDIT.md)
- [AI Watchdog](docs/WATCHDOG.md)
- [Demo Script & Verification](docs/DEMO.md)
- [Known Limitations](docs/LIMITATIONS.md)
- [Compte rendu d'avancement (PDF)](docs/rapport/Compte_Rendu_Avancement_Asclepius.pdf)
- [UML Diagrams](docs/diagrams/)
- [Design Report (PDF, French)](docs/rapport/Rapport_Conception_Asclepius.pdf)

## Tech Stack

- ASP.NET Core MVC (.NET 10)
- EF Core (Code First) + SQL Server
- ASP.NET Core Identity (RBAC: Admin / Doctor / Patient)
- Bogus (synthetic data)
- AI Watchdog (ML.NET detection + Groq-written alert text; prototype notes in `Services/AI/Spike/SPIKE-NOTES.md`)

## Prerequisites

- .NET 10 SDK (`global.json` pins the 10.0.x band; `dotnet --list-sdks` must show a 10.0 SDK)
- ASP.NET Core 10 runtime — check with `dotnet --list-runtimes`; `Microsoft.AspNetCore.App 10.x` must be listed, not only `11.x`
- SQL Server (one of):
  - SQL Server LocalDB (Windows)
  - SQL Server Express / Developer
  - SQL Server in Docker (Linux/macOS/Windows)

## Local Setup

1. Configure a SQL Server connection string **and an AES key** in `appsettings.Development.json` (gitignored):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=AsclepiusDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "Encryption": {
    "Key": "<output of: openssl rand -base64 32>"
  }
}
```

`Encryption:Key` encrypts the `Encrypted*` medical columns (AES-256-GCM). Generate it once per machine, never commit it; the app refuses to start without it. Details: [docs/ENCRYPTION.md](docs/ENCRYPTION.md).

Linux/macOS Docker example:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=AsclepiusDb;User Id=sa;Password=<YourStrong!Passw0rd>;TrustServerCertificate=True;MultipleActiveResultSets=true"
  },
  "Encryption": {
    "Key": "<output of: openssl rand -base64 32>"
  }
}
```

2. Restore, apply migrations, and run:

```bash
dotnet restore
dotnet ef database update
dotnet run
```

## Synthetic Data Seeder (W1-03)

Deterministic Bogus seeder (`Data/DbSeeder.cs`, fixed `Randomizer.Seed = 42`) runs automatically in Development or explicitly:

```bash
dotnet run -- --seed
```

Behavior:
- Idempotent: skips synthetic patient/record/log generation when `Patients` already contains rows (safe to re-run).
- SQL Server only (project standardized on SQL Server per #2 audit).
- Seeds roles (`Admin`, `Doctor`, `Patient`), demo users (1 admin, 8 doctors, 3 patient accounts), **3,200 synthetic patients** (`[SYNTHETIC]` names, `SYN-000001`..`SYN-003200` IDs), 1-3 medical records per patient, and 220 baseline audit logs.
- Diagnosis, prescription and national id are encrypted with AES-256-GCM by the EF value converter (#6); the database stores `v1:...` ciphertext only.

Seeded demo accounts (local dev only):

| Role | Email | Password |
| --- | --- | --- |
| Admin | `admin@asclepius.local` | `Asclepius!Passw0rd123` |
| Doctor | `dr.01@asclepius.local` .. `dr.08@asclepius.local` | `Asclepius!Passw0rd123` |
| Patient | `patient.01@asclepius.local` .. `patient.03@asclepius.local` | `Asclepius!Passw0rd123` |

Roles and policies: see [docs/SECURITY.md](docs/SECURITY.md). Authorization is
secure-by-default (`RequireAuthenticatedUser` fallback); only `HomeController` and the
Identity pages are anonymous, and `/Admin` requires the `Admin` role.

> SQL Server only. `dotnet ef database update` must run against a reachable SQL Server instance.

## Team

- **Yushi5058**: Data Security, Database Management (EF Core migration lock), Admin UI, Merge Manager
- **Knizmo**: Core App Logic, Clinical UI, AI Watchdog, DLP
