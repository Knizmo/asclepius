# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Stack

ASP.NET Core MVC (.NET 10), EF Core + SQL Server, ASP.NET Core Identity, server-rendered Razor views, Bootstrap base + project design tokens in `wwwroot/css/site.css`.

## Users

- **Security Admin (Yushi5058):** reviews alert feed, audit trails and account lock state during incident response and the live defense demo.
- **Doctor (Knizmo):** opens assigned patient charts during clinical work; must never see unassigned patients.
- **Patient:** views only their own medical record.

## Product Purpose

Asclepius is a one-month medical-records MVP that makes every access auditable, protects sensitive fields at rest, surfaces anomalous behavior through an AI watchdog, and demonstrates DLP-safe exports.

## Positioning

A working security-operations loop inside a clinical portal: encrypted records, an append-only audit trail, anomaly detection, and admin lock/unlock controls in one server-rendered app.

## Operating Context

Evaluated in a classroom defense on a laptop, on a SQL Server container, with seeded synthetic data and three demo roles. Screens are operated in a bright room during a live walkthrough; clarity and trust matter more than decoration.

## Capabilities and Constraints

- Inferred visual surface: existing Bootstrap layout, no prior DESIGN.md or PRODUCT.md (labeled assumption for the impeccable init flow).
- Operate surfaces: clinical chart, patient record, admin security dashboard.
- SQL Server only; sensitive columns encrypted with AES-256-GCM; audit rows append-only.
- UI must remain usable on a 1366px laptop and a phone-width viewport, keyboard accessible, with visible focus states.

## Brand Commitments

Calm clinical utility: cool paper surfaces, deep ink, teal accent, restrained semantic colors for severity, monospace for IDs and timestamps.

## Evidence on Hand

Synthetic patients and records from `Data/DbSeeder.cs`; audit baseline from the seeded database; no real patient data.

## Product Principles

1. The record is the subject; chrome recedes.
2. Every refusal is visible and audited.
3. Dense operational data stays scannable, with one clear next action per panel.
4. States have words: empty, loading, denied and error states explain the next step.

## Accessibility & Inclusion

WCAG 2.2 AA contrast target, semantic tables with captions/headers, visible focus rings, no color-only severity signaling.
