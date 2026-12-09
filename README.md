# Asclepius

ASP.NET Core MVC medical records portal (1-month MVP) focused on auditability, field-level encryption, AI watchdog alerting, and DLP-safe exports.

## Docs

- [Project Overview](docs/OVERVIEW.md)
- [Proposed Structure](docs/STRUCTURE.md)
- [Team Workflow](docs/WORKFLOW.md)
- [Database Schema](docs/SCHEMA.md)
- [Database Setup & Migrations](docs/DATABASE.md)
- [UML Diagrams](docs/diagrams/)

## Tech Stack

- ASP.NET Core MVC (.NET 10)
- EF Core (Code First) + SQL Server
- ASP.NET Core Identity (RBAC: Admin / Doctor / Patient)
- Bogus (synthetic data)
- AI Watchdog (ML.NET or LLM API, prototyped in Week 1)

## Prerequisites

- .NET 10 SDK
- SQL Server (one of):
  - SQL Server LocalDB (Windows)
  - SQL Server Express / Developer
  - SQL Server in Docker (Linux/macOS/Windows)

## Local Setup

1. Configure a SQL Server connection string in `appsettings.Development.json` (this file is gitignored):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=AsclepiusDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```

Linux/macOS Docker example:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=AsclepiusDb;User Id=sa;Password=<YourStrong!Passw0rd>;TrustServerCertificate=True;MultipleActiveResultSets=true"
  }
}
```

2. Restore, apply migrations, and run:

```bash
dotnet restore
dotnet ef database update
dotnet run
```

> SQL Server only. `dotnet ef database update` must run against a reachable SQL Server instance.

## Team

- **Yushi5058**: Data Security, Database Management (EF Core migration lock), Admin UI, Merge Manager
- **Knizmo**: Core App Logic, Clinical UI, AI Watchdog, DLP
