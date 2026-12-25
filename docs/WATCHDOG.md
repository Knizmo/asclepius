# AI Watchdog (#9)

A background service reads new `AuditLogs` rows, detects abnormal behaviour, writes `SecurityAlerts` and locks the account when the risk is critical.

## One cycle (every 60 seconds)

1. Load the rows with `IsScanned = 0`, plus the last 14 days for comparison.
2. Check each user separately, with plain rules and ML.NET spike detection.
3. Create one alert per user, for the most serious finding.
4. If it is Critical, lock the account.
5. Mark the rows as scanned, in the same transaction as the alert and the lock.

## Rules and thresholds

| Rule | Fires when | Severity |
| --- | --- | --- |
| `BULK_READ` | 200+ records read in 5 minutes | Critical, account locked |
| `EXPORT_SPREE` | 3+ bulk exports, blocked or not, in 1 hour | Critical, account locked |
| `DENIED_SPREE` | 5+ refused requests in 10 minutes | High |
| `NEW_IP_VOLUME` | 10+ reads in 10 minutes from an IP new for this user | High |
| `OFF_HOURS` | 10+ reads in 1 hour at hours unusual for this user | Medium |
| `FAILED_LOGINS` | 5+ failed logins in 5 minutes | Medium |
| `ML_BURST` | ML.NET spike in reads per 5 minutes, at least 5 reads | Medium |
| `ML_LEAK` | ML.NET spike in reads per day of patients assigned to other doctors, at least 3 reads | Medium |

`AnomalyScore` is fixed per severity: 0.95, 0.75 and 0.5.

## Avoiding false alarms

- Only the two critical rules lock an account. If failed logins locked accounts, anyone could block a doctor by typing wrong passwords.
- `OFF_HOURS` and `NEW_IP_VOLUME` wait until 7 days after the first audit row of the user.
- `ML_LEAK` applies to doctors only, because only doctors have assigned patients.
- The anonymous account is ignored, because all visitors share it.
- No new alert is created while the user has an open alert that is as serious. A more serious finding still creates one.

On the sample data from #4 (1,909 events): 7 attacks out of 7 detected, 0 false alarms. On the seeded database (220 rows): 0 alerts.

## Account lock

- `IsSecurityLocked = true` blocks new logins.
- The security stamp is changed, so an open session ends within 10 seconds.
- The lock is written to `AuditLogs` as `ACCOUNT_LOCKED`. The actor is the anonymous account, because no user did it, and `TargetUserId` is the locked account.
- An admin gets an alert but is never locked, otherwise nobody could unlock accounts.

## Alert text

`Reason` starts with the facts: rule, count and time window. Groq adds a short sentence. It receives the rule, the account id, the time window and the count, never patient names or medical data. Without a key, or if Groq fails twice or takes more than 5 seconds both times, the alert keeps the facts only.

## Settings

Section `Watchdog` in the configuration: `IntervalSeconds` (60), `HistoryDays` (14), `GroqModel`. The key is read from the `GROQ_API_KEY` environment variable and is never committed.

## For the admin dashboard (#11)

- To unlock: use **Unlock** on the Accounts page. It also resolves the open alerts of the user, so a new attack creates a new alert.
- To find the audit rows of an alert: filter `AuditLogs` by `UserId` (the account named in the alert) and by the time window in `Reason`, not by `DetectedAt`.

## Attack simulation (#12)

The admin overview has a **Simulate Bulk Data Theft** button for the live demo. One click plays an attack by `dr.05`:

1. It writes one `ATTACK_SIMULATION` row: the admin is the actor, the doctor is the target.
2. It writes 250 `VIEW_RECORD` rows spread over one minute.
3. It asks the real export limiter (#10) for 3 exports of 250 patients. All are refused and written as `BULK_EXPORT_BLOCKED`.

The button never creates the alert or the lock. The watchdog finds the rows in its next cycle and reacts as it would to a real attack. The simulated rows have the IP address `simulation`, so they are easy to recognise.

To play it again, unlock `dr.05` on the Accounts page. For a faster demo, start the app with a 10-second cycle:

```powershell
$env:Watchdog__IntervalSeconds = "10"
dotnet run
```

The button is for admins only and works only in the Development environment, because it writes false activity under the name of a doctor.

## Known limits

- An attack is detected at the next cycle, so up to 60 seconds after it starts.
- Alerts have no direct link to their audit rows: use the user and the time window.
- The sample attacks are synthetic and written by us.
- A slow leak can become the new "normal" for ML.NET after several days.
