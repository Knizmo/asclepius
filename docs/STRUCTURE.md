# Proposed ASP.NET Core MVC Folder Structure

Structure agreed in Week 1 (#1, #2) so both developers can work in parallel with minimal merge conflicts. Ownership is by file/folder, not by feature area, to keep diffs disjoint.

```
Asclepius/
├── Controllers/
│   ├── HomeController.cs                 # shared / both (setup only)
│   ├── AdminController.cs                # Yushi5058
│   ├── AccountController.cs              # Yushi5058
│   ├── DoctorController.cs               # Knizmo
│   ├── PatientController.cs              # Knizmo
│   └── ExportController.cs               # Knizmo
├── Models/
│   ├── Patient.cs                        # Yushi5058
│   ├── MedicalRecord.cs                  # Yushi5058
│   ├── AuditLog.cs                       # Yushi5058
│   ├── SecurityAlert.cs                  # Yushi5058
│   ├── ApplicationUser.cs                # Yushi5058
│   └── ViewModels/                       # per owning controller
│       ├── Admin/                        # Yushi5058
│       └── Clinical/                     # Knizmo
├── Data/
│   ├── ApplicationDbContext.cs           # Yushi5058
│   ├── Migrations/                       # Yushi5058 ONLY (migration lock); SQL Server InitialCreate
│   │   ├── <timestamp>_InitialCreate.cs
│   │   ├── <timestamp>_InitialCreate.Designer.cs
│   │   └── ApplicationDbContextModelSnapshot.cs
│   ├── Seeders/
│   │   ├── IdentitySeeder.cs             # Yushi5058
│   │   └── SyntheticPatientSeeder.cs     # Yushi5058
│   └── Configurations/                   # Yushi5058
├── Services/
│   ├── Security/                         # Yushi5058
│   │   ├── FieldEncryptionService.cs
│   │   └── AccountLockService.cs
│   ├── Audit/                            # Knizmo (#7): writes AuditLogs rows
│   │   ├── AuditActions.cs
│   │   ├── AnonymousActor.cs
│   │   ├── IAuditLogService.cs
│   │   ├── AuditLogService.cs
│   │   └── AuditLogAppendOnlyInterceptor.cs
│   ├── AI/                               # Knizmo
│   │   ├── WatchdogOptions.cs
│   │   ├── AuditAnomalyDetector.cs
│   │   ├── WatchdogWorker.cs
│   │   └── Spike/                        # issue #4 detectors, used by the watchdog (#9)
│   │       ├── SPIKE-NOTES.md            # findings, recommendation, proposed rules
│   │       ├── SpikeModels.cs
│   │       ├── SampleDataGenerator.cs
│   │       ├── RuleDetector.cs
│   │       ├── MlDetector.cs
│   │       ├── SpikeEvaluation.cs
│   │       ├── AlertTextWriter.cs
│   │       └── Fixtures/                 # audit-sample.json, audit-sample.answers.json
│   └── DLP/                              # Knizmo
│       ├── PiiMasker.cs, ExportPdf.cs
│       ├── SafeExportService.cs
│       └── DownloadRateLimiter.cs
├── Middleware/
│   ├── AuditAttribute.cs                 # Knizmo
│   └── AuditCaptureMiddleware.cs         # Knizmo (uses Yushi5058's AuditLog model)
├── Views/
│   ├── Admin/                            # Yushi5058
│   │   ├── Dashboard.cshtml
│   │   ├── Alerts.cshtml
│   │   ├── AuditLogs.cshtml
│   │   └── Accounts.cshtml
│   ├── Clinical/                         # Knizmo
│   │   ├── Doctor/
│   │   └── Patient/
│   ├── Shared/                           # shared — coordinate before editing
│   └── Home/                             # shared
├── wwwroot/
│   ├── css/admin/                        # Yushi5058
│   ├── css/clinical/                     # Knizmo
│   ├── js/admin/                         # Yushi5058
│   └── js/clinical/                      # Knizmo
├── docs/                                 # docs/project-setup branch; Yushi5058 merges
├── Program.cs                            # shared — DI registrations, coordinate before editing
├── appsettings.json                      # shared — no secrets
└── Asclepius.csproj                      # shared — package adds require a note in the PR
```

## Ownership Rules

| Owner | Owns |
| --- | --- |
| **Yushi5058** | `Data/` (including all migrations), `Models/` entities, `Services/Security/`, `Controllers/AdminController.cs`, `Controllers/AccountController.cs`, `Views/Admin/`, `wwwroot/css/admin/`, `wwwroot/js/admin/`, merge manager |
| **Knizmo** | `Controllers/DoctorController.cs`, `Controllers/PatientController.cs`, `Controllers/ExportController.cs`, `Views/Clinical/`, `Services/AI/`, `Services/DLP/`, `Services/Audit/`, `Middleware/`, `wwwroot/css/clinical/`, `wwwroot/js/clinical/` |

- Shared files (`Program.cs`, `appsettings*.json`, `Asclepius.csproj`, `Views/Shared/`, `Views/_ViewImports.cshtml`) require a note in the PR describing the change so the other developer does not overwrite it.
- `Data/Migrations/` is locked: only **Yushi5058** runs `dotnet ef migrations add` and commits snapshot changes.
- Knizmo consumes models/services owned by Yushi5058 through interfaces; do not edit the implementation files directly.
