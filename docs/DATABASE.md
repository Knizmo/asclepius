# Database Setup (SQL Server) — Asclepius

SQL Server only. No SQLite. Local DB is per-developer; **never commit** `appsettings.Development.json` or real credentials.

## 1) Run SQL Server (pick one)

### Option A — Podman/Docker (recommended on Linux/macOS)

Create a project container (SQL Server 2025 Express example):

```bash
podman run -d --name asclepius-mssql-2025-express \
  -e 'ACCEPT_EULA=Y' \
  -e 'MSSQL_PID=Express' \
  -e 'MSSQL_SA_PASSWORD=Asclepius!Passw0rd123' \
  -p 14334:1433 \
  -v asclepius-mssql-2025-express-data:/var/opt/mssql \
  mcr.microsoft.com/mssql/server:2025-latest
```

Start/stop:

```bash
podman start asclepius-mssql-2025-express
podman stop asclepius-mssql-2025-express
podman ps --filter name=asclepius-mssql-2025-express
```

> If port `1433` is free you can use `-p 1433:1433`. If not, use another host port (example above uses `14334`) and match it in your connection string.

### Option B — Windows LocalDB

Use the default LocalDB instance installed with Visual Studio / SQL Server Express.

### Option C — SQL Server Express/Developer (native install)

Use your local instance name/port and SA or Windows auth.

## 2) Configure connection string (local only)

Create/edit `appsettings.Development.json` in the project root (gitignored):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,14334;Database=AsclepiusDb;User Id=sa;Password=Asclepius!Passw0rd123;TrustServerCertificate=True;MultipleActiveResultSets=true"
  }
}
```

Windows LocalDB variant:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=AsclepiusDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```

The app also needs an AES key for column encryption (#6). Add it to the same file:

```json
{
  "Encryption": {
    "Key": "<output of: openssl rand -base64 32>"
  }
}
```

`dotnet ef` commands need it too — export `Encryption__Key` or keep it in `appsettings.Development.json`.

Notes:
- Keep real passwords only in `appsettings.Development.json` or user-secrets.
- `appsettings.json` stays a safe placeholder.
- Connection string name must remain `DefaultConnection` (matches `Program.cs`).

## 3) Restore + apply migrations

Run after clone and after every pull that includes new migrations:

```bash
dotnet restore
dotnet ef database update
```

This creates/updates `AsclepiusDb` on the configured SQL Server using migrations in `Data/Migrations/`.

Verify (optional, container):

```bash
podman exec -it asclepius-mssql-2025-express /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U sa -P 'Asclepius!Passw0rd123' -C \
  -Q "SELECT name FROM sys.databases; USE AsclepiusDb; SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE='BASE TABLE';"
```

## 4) Run the app

```bash
dotnet run
```

## 5) Migrations workflow (team)

- **Migration lock:** only **Yushi5058** runs `dotnet ef migrations add ...` and commits `Data/Migrations/*` + `ApplicationDbContextModelSnapshot.cs`.
- **Knizmo:** never create migrations. If schema change needed, request it in the issue/PR; after merge run `dotnet ef database update`.

When Yushi5058 adds a migration:

```bash
dotnet ef migrations add <Name> --output-dir Data/Migrations
dotnet ef database update
dotnet build
```

Then commit migration files + snapshot and open PR with label `migration-lock`.

## 6) Common issues

- **`NETSDK1226: Prune Package data not found .NETCoreApp 10.0 Microsoft.AspNetCore.App`** — the .NET 10 SDK is installed but the ASP.NET Core 10 runtime is missing (an ASP.NET Core 11 runtime alone is not enough for a `net10.0` project). Check `dotnet --list-runtimes`; install the matching runtime, e.g. `dotnet-install.sh --channel 10.0 --runtime aspnetcore`. It is a toolchain problem, not a project problem — `-p:AllowMissingPrunePackageData=true` only silences the check and the app still cannot run.

- **Connection refused / timeout**: container not running or wrong port. Check `podman ps` and port mapping.
- **Login failed for user 'sa'**: wrong password or SQL Server not ready yet (wait a few seconds after start).
- **LocalDB not supported on this platform**: you're on Linux/macOS; use Docker/Podman SQL Server.
- **Pending model changes warning**: pull latest `main` and run `dotnet ef database update`; if you changed models, ask Yushi5058 (migration lock).
- **Certificate error**: keep `TrustServerCertificate=True` for local dev.

## Quick reference (this repo's dev container)

```text
Container: asclepius-mssql-2025-express
Image:     mcr.microsoft.com/mssql/server:2025-latest (Express)
Host:      localhost,14334
DB:        AsclepiusDb
User:      sa
```
