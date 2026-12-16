\# Audit logging (#7)



Every sensitive action is written to the `AuditLogs` table: who did it, what, which patient, from which IP, and when. This page explains how it works and how to use it from a new endpoint.



\## What is recorded



| Action | Written when | Written by |

| --- | --- | --- |

| `VIEW\_RECORD`, `EDIT\_RECORD`, `SAFE\_EXPORT` | a request to an endpoint marked `\[Audit(...)]` succeeds (status below 400) | `Middleware/AuditCaptureMiddleware` |

| `UNAUTHORIZED\_ACCESS` | a visitor is refused a page: wrong role, or not signed in | cookie events in `Program.cs` |

| `LOGIN\_FAIL` | a sign-in fails: wrong password, locked out, or suspended | `Areas/Identity/Pages/Account/Login.cshtml.cs` |

| `BULK\_EXPORT`, `BULK\_EXPORT\_BLOCKED` | export code calls `IAuditLogService.LogAsync(...)` directly with the row count (#10) | export code |



Names are constants in `Services/Audit/AuditActions.cs`. Each row stores `UserId`, `PatientIdAccessed` (nullable), `ActionType`, `IpAddress`, `Timestamp` (UTC) and `RecordsAffectedCount`. `IsScanned` stays `false`: only the watchdog (#9) sets it. Successful logins are not recorded.



\## Audit a new endpoint



```csharp

\[HttpGet("/patients/{patientId:int}")]

\[Audit(AuditActions.ViewRecord)]

public IActionResult Details(int patientId) { ... }

```



\- The patient comes from a route value named exactly `patientId`. Any other name gives a row without a patient. The default `{id}` is not used, because it could be a record id.

\- A row is written only if the request ends with a status below 400. An action-level `\[Audit]` wins over a controller-level one.

\- For exports and other non-page work, inject `IAuditLogService` and call `LogAsync(action, patientId, recordsAffected)`.



\## Who is the actor



| Situation | Row is filed under |

| --- | --- |

| Signed-in user | that user |

| Failed login, email exists | that account (found by email) |

| Nobody signed in, or unknown email | the reserved anonymous account |



`AuditLogs.UserId` is a required foreign key, so every row needs a user. The anonymous account has a fixed id (`00000000-0000-0000-0000-00000000a0a0`), email `anonymous@asclepius.invalid`, role `Anonymous`, no password and `IsSecurityLocked = true`, so nobody can sign in as it. `AnonymousActor.EnsureAsync` creates it at startup if it is missing. The admin dashboard (#11) should hide it, and the watchdog (#9) should not treat it as one person: all anonymous visitors share it.



\## Failure behaviour



`IAuditLogService.LogAsync` never throws. It saves through its own `DbContext` and connection, so a failed audit write cannot damage the request's own database work. On failure it logs `Audit write failed for <ACTION>; the request continues.` and the request carries on. The row is lost, which is the trade-off the issue asks for.



\## Append-only



`AuditLogAppendOnlyInterceptor` runs on every `SaveChanges`. It refuses to edit or delete an existing `AuditLogs` row, except for changes limited to `IsScanned` and `ScannedAt`.



Limit: `ExecuteUpdate`, `ExecuteDelete` and raw SQL skip the interceptor, and so does anyone with direct database access. Real tamper protection needs the database to deny `UPDATE` and `DELETE` on the table (a permission or a trigger). That is not done here.



\## Known limits



\- `PatientIdAccessed` has a foreign key to `Patients`. A success response for a patient id that does not exist would fail to save its row (logged, not raised).

\- `IpAddress` is the direct connection address. Behind a reverse proxy it needs forwarded-headers configuration.

\- Anyone can create `LOGIN\_FAIL` rows by hammering the login form. Rate limiting is out of scope for #7.

\- Each anonymous request for a protected page writes one `UNAUTHORIZED\_ACCESS` row. Static files are marked `.AllowAnonymous()` in `Program.cs`; without that, every page load would add one row per CSS or JS file.



\## How it was verified



Against the seeded SQL Server database, with the seeded demo accounts:



| Check | Result |

| --- | --- |

| Anonymous opens `/Admin` | one `UNAUTHORIZED\_ACCESS` row, anonymous actor |

| `dr.01` opens `/Admin` | one `UNAUTHORIZED\_ACCESS` row, `dr.01` |

| `dr.01` opens a test page marked `\[Audit(ViewRecord)]` for patient 42 | `VIEW\_RECORD` row, patient 42 |

| Wrong password, known email / unknown email | `LOGIN\_FAIL` under that account / under the anonymous actor |

| Edit an existing row through EF | refused, row unchanged |

| `AuditLogs` table temporarily hidden | middleware, cookie-hook and login paths all still answered normally; one `Audit write failed` log line each; auditing worked again once the table was restored |



The test page was temporary and is not in the repo. There are no automated tests yet, because the project has no test project.

