# Asclepius — Team Workflow

## Roles

| Person | Owns |
| --- | --- |
| **Yushi5058** | Data Security, Database Management (sole owner of EF Core migrations), Admin UI, Merge Manager (reviews and merges **all** PRs into `main`) |
| **Knizmo** | Core App Logic, Clinical UI (Doctor/Patient views), AI Watchdog, DLP |

## Branching Rules

- **No direct pushes to `main`.** `main` only receives reviewed PR merges.
- All work happens on `feat/*`, `fix/*`, or `docs/*` branches, cut from current `main`.
- Suggested branch names are listed in each issue; use them unless a conflict requires a variant.
- Keep branches focused: one issue per branch, one PR per branch.
- Rebase or merge `main` into the branch before requesting review; resolve conflicts with the other owner rather than overwriting their files.

## PR & Merge Rule

- Every PR targets `main`.
- Every PR is reviewed and merged **exclusively by Yushi5058**.
- Add label `needs-merge-review` when opening a PR; add `migration-lock` if the PR touches EF Core migrations.
- PR description must state: issue link, what changed, how it was tested, and any shared-file edits.
- Do not self-merge; do not merge someone else's PR unless you are Yushi5058.

## EF Core Migration Lock

- Only **Yushi5058** runs `dotnet ef migrations add` and `dotnet ef database update`, and commits `Data/Migrations/` plus the model snapshot.
- If Knizmo needs a schema change, open/comment on the relevant issue describing the requirement; Yushi5058 adds the migration.
- Prevents concurrent edits to the EF Core snapshot and conflicting migration IDs.

## Developer Onboarding / Binôme Setup (SQL Server)

Full step-by-step: **[docs/DATABASE.md](DATABASE.md)** (container setup, connection string, migrations, troubleshooting).

- **SQL Server only.** Use LocalDB (Windows), SQL Server Express/Developer, or SQL Server in Docker (Linux/macOS).
- Each dev configures a local connection string in `appsettings.Development.json` (gitignored), never in committed `appsettings.json` secrets.
- After pulling `main` (or after a migration PR merges), both **Yushi5058** and **Knizmo** must run:

```bash
dotnet restore
dotnet ef database update
```

- If SQL Server is unreachable, fix the local connection string / container first; do not switch providers.
- Migration PRs must include `Data/Migrations/*` and `ApplicationDbContextModelSnapshot.cs` and carry the `migration-lock` label.

## 4-Week Execution Order

| Order | Issue | Week | Task | Owner | Depends on |
| --- | --- | --- | --- | --- | --- |
| 1 | #1 | W1 | Initialize ASP.NET Core MVC solution & folder structure | Knizmo | — |
| 2 | #2 | W1 | Design EF Core models & initial migration (schema freeze) | Yushi5058 | #1 |
| 3 | #3 | W1 | Seed 3,000+ synthetic patient records using Bogus | Yushi5058 | #2 |
| 4 | #4 | W1 | Prototype AI Watchdog (ML.NET detection + LLM alert text) | Knizmo | Parallel with #2/#3 |
| 5 | #5 | W2 | ASP.NET Core Identity & RBAC (Admin / Doctor / Patient) | Yushi5058 | #2 |
| 6 | #6 | W2 | Column-level AES / DataProtection encryption | Yushi5058 | #5 |
| 7 | #7 | W2 | Automated AuditLog capture middleware/service | Knizmo | #2, #5 |
| 8 | #8 | W3 | Clinical UI (Doctor & Patient views) | Knizmo | #5, #6, #7 |
| 9 | #9 | W3 | AI Watchdog: anomaly detection + auto-lock | Knizmo | #4, #7 |
| 10 | #10 | W3 | DLP safe export (masked CSV/PDF + rate limiting) | Knizmo | #6, #7 |
| 11 | #11 | W3 | Admin security dashboard UI | Yushi5058 | #5, #7 |
| 12 | #12 | W4 | Simulate Bulk Data Theft trigger + dashboard integration | Knizmo | #9, #11 |
| 13 | #13 | W4 | End-to-end security verification, polish, defense prep | Yushi5058 | #8, #10, #12 |

## Daily Loop

1. Pick the next issue in order (or a parallel one whose dependencies are merged).
2. Cut the suggested branch; implement, test locally, and commit with a conventional commit message.
3. Push and open a PR to `main` with `needs-merge-review` (and `migration-lock` if applicable).
4. Yushi5058 reviews, requests changes if needed, then merges. Close the issue via the PR.
