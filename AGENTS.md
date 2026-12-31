# AGENTS.md — Asclepius

Project instructions for anyone (human or agent) working in this repository. Read this before opening a branch.

## Who may merge

**Yushi5058 is the merge manager. Every PR into `main` is reviewed and merged by Yushi5058, nobody else.**

- Do not merge your own PR. Open it, request review, wait.
- Reviewers approve with `gh pr review <n> --approve`; the merge is `gh pr merge <n> --merge --delete-branch`.
- `main` is never pushed to directly. No exceptions, including documentation-only changes.
- If you are an agent acting for Knizmo, stop at "PR opened + review requested". If you are acting for Yushi5058, you may merge.

This mirrors `docs/WORKFLOW.md`; that document is the source of truth if the two ever disagree.

## The project

ASP.NET Core MVC (.NET 10) medical-records portal, one-month MVP. Focus: auditability, column encryption, AI watchdog anomaly detection, DLP-safe exports.

| Layer | Choice |
| --- | --- |
| Database | **SQL Server only** (LocalDB, Express, or container). No SQLite. |
| ORM | EF Core code-first, migrations in `Data/Migrations/` |
| Auth | ASP.NET Core Identity, roles `Admin` / `Doctor` / `Patient` |
| Encryption | AES-256-GCM value converter for `Encrypted*` columns |
| Audit | `IAuditLogService` + `[Audit]` middleware, append-only `AuditLogs` |
| Detection | ML.NET (in `Services/AI/`) + Groq only for alert wording |

## Branch and PR rules

- Branch from up-to-date `main`: `feat/*`, `fix/*`, `docs/*`, `chore/*`.
- One issue per branch, one PR per branch. Conventional Commits, imperative subject.
- PR body states: what changed, why, how it was verified, and **which shared files you edited**.
- Labels: `needs-merge-review` on every PR; `migration-lock` if it touches `Data/Migrations/`.

## Migration lock

Only **Yushi5058** runs `dotnet ef migrations add` / `database update` and commits `Data/Migrations/*` plus the snapshot. Knizmo requests schema changes in the issue; the migration is produced by Yushi5058.

Check before merging a schema PR:

```bash
dotnet ef migrations has-pending-model-changes   # must say "No changes..."
```

## Commands

```bash
dotnet restore
dotnet build
dotnet ef database update
dotnet run                     # Development: seeds automatically
dotnet run -- --seed           # seed only, then exit
dotnet ef migrations add <Name> --output-dir Data/Migrations
```

SQL Server container used for verification:

```bash
podman start asclepius-mssql-2025-express   # localhost:14334, db AsclepiusDb, sa
```

## Local configuration and secrets

`appsettings.Development.json` is gitignored and holds two things:

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=localhost,14334;Database=AsclepiusDb;User Id=sa;Password=...;TrustServerCertificate=True" },
  "Encryption": { "Key": "<openssl rand -base64 32>" }
}
```

- Never commit the encryption key, SQL password, Groq key (`GROQ_API_KEY`), or `appsettings.Development.json`.
- The app refuses to start without `Encryption:Key`; losing it makes existing ciphertext unreadable.
- `dotnet ef` commands also need the key, because the design-time host builds the same `DbContext`.

## Documentation map

| File | Contents |
| --- | --- |
| `docs/OVERVIEW.md` | scope, stack, real-world framing |
| `docs/STRUCTURE.md` | folder ownership (who edits what) |
| `docs/WORKFLOW.md` | roles, branch/PR/merge rules, 4-week plan |
| `docs/SECURITY.md` | roles, policies, identity hardening, 403 path |
| `docs/ENCRYPTION.md` | cipher format, key handling, search limits |
| `docs/AUDIT.md` | audit capture, append-only interceptor, anonymous actor |
| `docs/SCHEMA.md` | tables, columns, indexes, diagram alignment |
| `docs/DATABASE.md` | SQL Server setup for a new machine |
| `docs/diagrams/*.puml` | the seven UML diagrams (source of truth for entities) |

Diagrams are authoritative for entity and field names. If code and diagram disagree, fix the diagram only when the code is right — and say so in the PR.

## Verification expectations

- `dotnet build` must be clean (0 warnings, 0 errors) before a PR is opened.
- Behaviour changes get exercised against SQL Server, not just compiled; put the commands and observed output in the PR body.
- Nothing merges with a known failing check.
