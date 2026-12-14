# AI Watchdog spike notes (issue #4 / W1-04)

Written 2026-12-12. This folder is a **prototype**. Nothing here is wired into the app, the database or Identity.
The real watchdog is issue #9 (W3-02).

## Decision

- **Detection:** local ML.NET (plus a few plain rules). It runs on our own server and works offline.
- **Alert wording:** an LLM through the Groq API. It only turns an alert into a short sentence.
- We did **not** run an ML.NET vs LLM comparison. The team decided on this split before building.

## What is in this folder

| File | What it does |
| --- | --- |
| `SpikeModels.cs` | `SpikeAuditEvent` (same fields as `AuditLog`), `AnswerKeyEntry`, the 7 action names |
| `SampleDataGenerator.cs` | builds the fake audit data and the answer key; fixed seed, so it is identical on every machine |
| `Fixtures/audit-sample.json` | 1,909 audit events over 14 days (one JSON event per line) |
| `Fixtures/audit-sample.answers.json` | the answer key: 7 attacks that must alert, 2 decoys that must not |
| `RuleDetector.cs` | six plain rules |
| `MlDetector.cs` | ML.NET spike detection (`Microsoft.ML` + `Microsoft.ML.TimeSeries` 6.0.0) |
| `SpikeEvaluation.cs` | loads the fixtures and scores alerts against the answer key |
| `AlertTextWriter.cs` | Groq call for the alert wording, with a template fallback |

Fixture SHA-256 (to check a regenerated copy is identical):
- `audit-sample.json`: `B387C1F9B20B34FAE1B3A2E4D258F5CFB9E0EC8CDCD2422E42D906A48B3555B4`
- `audit-sample.answers.json`: `E534F222480A731F448AD112A6C67DABE3D76A6921348D33743EC12FB56007CC`

## Test data

14 days starting Monday 2026-11-23 (UTC), 12 accounts: 8 doctors, 1 admin, 3 patients.
Normal doctors read 8-20 of their own patients per weekday between 08:00 and 18:00. They also edit, export and mistype a password now and then.

| Scenario | Kind | What happens |
| --- | --- | --- |
| BULK_READ | attack | dr.05 reads 250 records in under 5 minutes |
| EXPORT_SPREE | attack | dr.02 tries 4 bulk exports in 37 minutes |
| DENIED_SPREE | attack | dr.06 gets 12 refusals in 7 minutes |
| FAILED_LOGINS | attack | dr.04 fails to log in 8 times, then reads 15 records from a new IP |
| NEW_IP_VOLUME | attack | dr.07 reads 90 records in 20 minutes from a new IP |
| OFF_HOURS_SNOOPING | attack | dr.01 reads 35 random records at 03:10 |
| SLOW_LEAK | attack | dr.06 reads a few other doctors' patients, growing each day: 6, 12, 18, 24, 30 |
| TRAP_BUSY_DAY | decoy | dr.03 sees 70 of their own patients in one day, spread out |
| TRAP_NIGHT_SHIFT | decoy | dr.08 works nights on five days |

## Results

| Scenario | Rules | ML.NET |
| --- | --- | --- |
| BULK_READ | caught | caught |
| EXPORT_SPREE | caught | missed |
| DENIED_SPREE | caught | missed |
| FAILED_LOGINS | caught | caught |
| NEW_IP_VOLUME | caught | caught |
| OFF_HOURS_SNOOPING | caught | caught |
| SLOW_LEAK | **missed** | caught |
| TRAP_BUSY_DAY | quiet | quiet |
| TRAP_NIGHT_SHIFT | quiet | quiet |
| **False alarms** | 0 | 0 |

Rules and ML.NET together catch all 7 attacks and stay quiet on both decoys.

## What we learned

1. **Rules and ML cover each other.** Rules miss the slow leak because it never bursts. ML misses the refusals and failed exports because they are only a few explicit events, not a volume spike.
2. **Daily totals cannot tell a slow leak from a busy day.** The 70-read busy day only stayed quiet because the detector needs a few days of history before it can flag anything. The signal that separates them is **reads of patients not assigned to that doctor** (`Patient.AssignedDoctorId` exists in the real model).
3. **The slow leak is flagged only at its start.** ML.NET flagged the 6- and 12-read days, then got used to the higher numbers (it compares each day with the last 7). One early alert is enough to act on, but a patient attacker who ramps up slowly enough could hide.
4. **Spike detection needs a minimum size.** Without a floor it flagged windows with only 2-3 reads. We alert only for 5+ reads per 5 minutes and 3+ unassigned reads per day.
5. **Every detector needs history, and a new account has none.** ML.NET cannot flag anything until it has a few days of data, so it is blind for a new account. The rules are not blind but too noisy: their baseline is the first 7 days of the whole dataset, not of each account. An account with no reads in that week has no usual hours and no known IPs, so every read counts as off-hours or from a new IP (`OFF_HOURS` and `NEW_IP_VOLUME` both use this baseline). In a test, 12 ordinary 10:00 reads from a new account raised `OFF_HOURS`; the same reads from an established doctor raised nothing. #9 needs a baseline that starts on each account's first day, and a quieter rule or a warning level for accounts younger than a week.
6. **Groq works for wording.** 8 alerts took 200-610 ms each; every number, account and time in the messages matched the facts we sent, with no invented names or causes. Wording is sometimes odd, so keep the structured alert (rule, account, count, window) next to the text.
7. **Model names get retired.** `llama-3.1-8b-instant` was shut down on 16 Aug 2026 for free and developer accounts, so we use `openai/gpt-oss-20b`. The model name must be a **setting**, not hard-coded.

## Recommendation for #9

Build the watchdog as **rules + ML.NET spike detection**, with the LLM only for wording.

- Detection is local: no patient data leaves the server, it works offline, and it costs nothing per alert.
- The LLM prompt holds only the rule name, the account id, the time window and a count. Never patient names or medical data.
- If the key is missing, Groq is slow (over 5 seconds) or it errors, a fixed template is used, so an alert always has text.

### Proposed detection rules (first guesses, tune in #9)

Baseline = the first 7 days of the whole dataset (not of each user). A "usual" hour or IP is one this user used on at least 2 of those days.

| Rule | Fires when |
| --- | --- |
| `BULK_READ` | 200+ `VIEW_RECORD` in 5 minutes |
| `EXPORT_SPREE` | 3+ `BULK_EXPORT` / `BULK_EXPORT_BLOCKED` in 1 hour |
| `FAILED_LOGINS` | 5+ `LOGIN_FAIL` in 5 minutes |
| `DENIED_SPREE` | 5+ `UNAUTHORIZED_ACCESS` in 10 minutes |
| `OFF_HOURS` | 10+ reads in 1 hour at hours that are not usual for this user |
| `NEW_IP_VOLUME` | 10+ reads in 10 minutes from an IP this user never used |
| `ML_BURST` | reads per active 5-minute window is a spike (confidence 99, last 60 windows) and at least 5 reads |
| `ML_LEAK` | reads of **unassigned** patients per day is a spike (confidence 99, last 7 days) and at least 3 reads |

`ML_LEAK` is the "unusual patient access" rule.

### What #9 needs from other issues

- **#7 (AuditLog middleware)** must record all seven action names, including `LOGIN_FAIL`, `UNAUTHORIZED_ACCESS` and `BULK_EXPORT_BLOCKED`, with `UserId`, `PatientIdAccessed`, `IpAddress`, `Timestamp`.
- **Patient assignment** from `Patient.AssignedDoctorId` replaces the fake `IsAssigned` rule used here.
- **Auto-lock** is costly when wrong (a doctor locked out of patient records). Decide in #9 how high the bar is, for example two independent signals.
- **Groq key** goes in user-secrets or an environment variable (`GROQ_API_KEY`). Never commit it.

### What #9 must change in this code

- **Settings, not constants.** The Groq model name and the Groq-only request fields (`reasoning_effort`, `include_reasoning`, `max_completion_tokens`) go into configuration. Another model or provider may not accept them.
- **`MlDetector` refits on every run.** It trains a new model for each user and each metric. #9 needs a bounded sliding window of recent events and/or a cached model per user.
- **`AlertTextWriter` takes a raw `HttpClient`.** #9 should use a typed client from `IHttpClientFactory`, with a retry and timeout policy.
- **No committed tests.** #9 should add a test project. The web project compiles every `.cs` file under the repo root, so the tests folder must be excluded from it with `<Compile Remove="tests/**" />`; without that, the web build fails.

## Limits: read before trusting the numbers

- **The data is synthetic and we wrote the attacks.** 0 false alarms here only shows the pipeline works, not that it works on real traffic.
- **Normal traffic is far from every threshold** (normal peak: 3 reads per 5 minutes; the bulk-read rule needs 200). We did not test on noisy normal days, and we did not tune thresholds.
- **No severity levels** (Warning / High-Risk) were built. That is #9.
- The spike code compiles into the web project but nothing calls it. The only shared-file change is the two ML.NET packages in `Asclepius.csproj`.
- **Publish size.** The spike code and the two ML.NET packages are part of the publish output. A Release publish grows from about 110 MB (`main`) to about 389 MB, mostly ML.NET native libraries for every operating system. Nothing deploys yet and #9 replaces this folder and these packages, so we accept it for now. Excluding the spike from Release needs the packages made conditional and a restore with `-p:Configuration=Release`; a plain restore brings the full size back. #9 should decide this once the final packages are known.

## How to re-run

The scratch project is not in the repo. To run it again:

1. Create a console project **outside** the repo (.NET 10) and add the packages:
   `dotnet add package Microsoft.ML --version 6.0.0` and `dotnet add package Microsoft.ML.TimeSeries --version 6.0.0`.
2. In its `.csproj`, inside `<Project>`, add (with your real path):
   ```xml
   <ItemGroup>
     <Compile Include="C:\path\to\asclepius\Services\AI\Spike\**\*.cs" LinkBase="Spike" />
   </ItemGroup>
   ```
3. Replace its `Program.cs`:
   ```csharp
   using Asclepius.Services.AI.Spike;

   const string RepoSpike = @"C:\path\to\asclepius\Services\AI\Spike";
   var (events, answers) = SpikeEvaluation.LoadFixtures(Path.Combine(RepoSpike, "Fixtures"));

   var ruleAlerts = RuleDetector.Detect(events);
   var mlAlerts = MlDetector.Detect(events, e => SampleDataGenerator.IsAssigned(e.UserId, e.PatientIdAccessed ?? 0));
   var rules = SpikeEvaluation.Evaluate(ruleAlerts, answers);
   var ml = SpikeEvaluation.Evaluate(mlAlerts, answers);

   for (var i = 0; i < answers.Count; i++)
       Console.WriteLine($"{answers[i].Scenario,-20} rules: {(rules.Scenarios[i].Passed ? "PASS" : "FAIL")}  ML: {(ml.Scenarios[i].Passed ? "PASS" : "FAIL")}");
   Console.WriteLine($"False alarms  rules: {rules.FalseAlarms.Count}  ML: {ml.FalseAlarms.Count}");
   ```
4. For the Groq part, set the `GROQ_API_KEY` environment variable and call `new AlertTextWriter(new HttpClient(), key).WriteAsync(alert)` for any `SpikeAlert`.