# Asclepius — Project Overview

Asclepius is a one-month MVP of an ASP.NET Core MVC medical records portal. It demonstrates how a clinical records system can protect sensitive patient data from insider misuse and bulk exfiltration, while giving administrators a live security view of who accessed what.

The core idea: every patient-record access is audited, sensitive fields are encrypted at rest, an AI watchdog watches the audit stream for anomalous behavior, and DLP controls mask and throttle exports. A simulated data-theft attack provides an end-to-end demo of detection, account lockout, and alerting.

## MVP Scope (1 month)

### In scope

- ASP.NET Core MVC solution with Doctor, Patient, and Admin views.
- EF Core models for `Patient`, `MedicalRecord`, `AuditLog`, and `SecurityAlert`.
- SQL Server persistence with a frozen schema and initial migration.
- 3,000+ synthetic patient records generated with Bogus.
- ASP.NET Core Identity with RBAC: Admin, Doctor, Patient.
- Column-level encryption (AES / DataProtection) for sensitive medical fields.
- Automatic audit capture of user, patient accessed, action, timestamp, and IP.
- AI Watchdog (ML.NET anomaly detection with LLM-written alert text, prototyped in Week 1) leading to automatic account lockout.
- DLP safe export: PII-masked CSV/PDF and bulk-download rate limiting.
- Admin security dashboard: alerts, audit log table, account lock/unlock.
- "Simulate Bulk Data Theft" demo trigger and final security verification.

### Out of scope

- Production-grade hospital integration (HL7/FHIR, EHR interoperability).
- Multi-tenancy across hospitals or regions.
- Full HIPAA/GDPR compliance certification or legal audit.
- Real patient data, payment/billing, appointment scheduling, and prescribing.
- Distributed deployment, high availability, and 24/7 operations.
- Model training pipelines beyond the prototype and tuning needed for the demo.

## Tech Stack

| Layer | Choice | Purpose |
| --- | --- | --- |
| Web | ASP.NET Core MVC | Server-rendered clinical and admin UI |
| Data | EF Core (Code First) | Models, migrations, queries |
| Database | SQL Server (LocalDB / Express / Docker) | Persistence |
| Identity | ASP.NET Core Identity | Users, roles, lockout |
| Crypto | AES / ASP.NET Core DataProtection | Column-level field encryption |
| Test data | Bogus | 3,000+ synthetic patients and records |
| AI watchdog | ML.NET (detection) + Groq LLM API (alert wording only) | Audit anomaly detection and alert text |
| Exports | CSV / PDF generation with masking | DLP-safe downloads |
| GitHub | Issues, milestones, labels, PRs | Four-week execution pipeline |

## Real-World Use Cases

- **UEBA (User and Entity Behavior Analytics):** audit streams feed behavior models that flag unusual access volume, odd hours, or patients outside a clinician's normal caseload.
- **DLP (Data Loss Prevention):** masked exports and rate limits reduce the risk of bulk exfiltration through downloads that look like legitimate user activity.
- **Insider-threat detection:** a single privileged session doing hundreds of reads becomes an alert and an automatic account lock instead of silent data loss.
- **HIPAA / GDPR alignment:** technical safeguards for access control, audit trails, encryption at rest, and data minimization support the security and accountability requirements of these regimes.
- **Law 09-08 alignment:** the same controls support local cyberinformation-security obligations; applicability must be confirmed with the target jurisdiction before any real deployment.
- **Forensics and incident response:** append-only audit logs and alert records provide a timeline for investigating suspected misuse.

> Synthetic data only. No real patient information is used at any stage of this MVP.
