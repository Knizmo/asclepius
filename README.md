# Asclepius

ASP.NET Core MVC medical records portal (1-month MVP) focused on auditability, field-level encryption, AI watchdog alerting, and DLP-safe exports.

## Docs

- [Project Overview](docs/OVERVIEW.md)
- [Proposed Structure](docs/STRUCTURE.md)
- [Team Workflow](docs/WORKFLOW.md)

## Local Run

```bash
dotnet restore
dotnet build
dotnet run
```

Requires .NET 10 SDK. Default local DB is SQLite (`Data Source=app.db`) configured via `ConnectionStrings:DefaultConnection`.

## Team

- **Yushi5058**: Data Security, Database Management (EF Core migration lock), Admin UI, Merge Manager
- **Knizmo**: Core App Logic, Clinical UI, AI Watchdog, DLP
