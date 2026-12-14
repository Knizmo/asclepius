using System.Text.Json;

namespace Asclepius.Services.AI.Spike;

/// <summary>
/// Builds the sample audit data for the AI Watchdog spike (issue #4):
/// 14 days of normal traffic, 2 traps that must NOT alert, 7 attacks that must alert.
/// Fixed seed and fixed start date, so the output is identical on every machine.
/// </summary>
public static class SampleDataGenerator
{
    public const int Seed = 2026;
    public const int Days = 14;

    private const int PatientCount = 3200;   // same id range as DbSeeder
    private const int DoctorCount = 8;       // dr.01 .. dr.08, same as DbSeeder
    private const string AttackerIpA = "198.51.100.23";
    private const string AttackerIpB = "203.0.113.50";

    // A Monday. Fixed on purpose: never DateTime.UtcNow.
    private static readonly DateTime Start = new(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Dictionary<string, (string Kind, bool ExpectAlert)> Scenarios = new()
    {
        ["TRAP_BUSY_DAY"] = ("Trap", false),
        ["TRAP_NIGHT_SHIFT"] = ("Trap", false),
        ["BULK_READ"] = ("Attack", true),
        ["EXPORT_SPREE"] = ("Attack", true),
        ["DENIED_SPREE"] = ("Attack", true),
        ["FAILED_LOGINS"] = ("Attack", true),
        ["OFF_HOURS_SNOOPING"] = ("Attack", true),
        ["NEW_IP_VOLUME"] = ("Attack", true),
        ["SLOW_LEAK"] = ("Attack", true),
    };

    private sealed record Draft(
        string UserId, int? PatientId, string Action, string Ip, DateTime Time, int Count, string? Tag);

    public static (List<SpikeAuditEvent> Events, List<AnswerKeyEntry> Answers) Generate()
    {
        var rng = new Random(Seed);
        var drafts = new List<Draft>();

        void Add(string user, int? patient, string action, string ip, DateTime time, int count, string? tag = null)
            => drafts.Add(new Draft(user, patient, action, ip, time, count, tag));

        // ---------- Normal behaviour ----------
        for (var day = 0; day < Days; day++)
        {
            var weekday = day % 7 < 5;

            if (weekday)
            {
                // Day-shift doctors dr.01..dr.07: 8-20 own patients, 08:00-18:00.
                for (var doc = 1; doc <= 7; doc++)
                {
                    if (doc == 3 && day == 2) continue;   // replaced by the busy-day trap below

                    var user = DoctorId(doc);
                    var views = rng.Next(8, 21);
                    for (var i = 0; i < views; i++)
                    {
                        var patient = OwnPatient(rng, doc);
                        var time = RandomTime(rng, day, 8, 18);
                        Add(user, patient, SpikeActions.ViewRecord, DoctorIp(doc), time, 1);

                        if (rng.NextDouble() < 0.20)   // sometimes the doctor edits the record afterwards
                            Add(user, patient, SpikeActions.EditRecord, DoctorIp(doc),
                                time.AddMinutes(rng.Next(2, 15)), 1);
                    }

                    if (rng.NextDouble() < 0.15)   // a masked export now and then
                        Add(user, null, SpikeActions.SafeExport, DoctorIp(doc),
                            RandomTime(rng, day, 9, 17), rng.Next(1, 26));

                    if (rng.NextDouble() < 0.08)   // a typo in the password at the start of the day
                        Add(user, null, SpikeActions.LoginFail, DoctorIp(doc),
                            RandomTime(rng, day, 7.5, 9), 0);
                }

                // Admin: a few views on weekdays.
                var adminViews = rng.Next(0, 4);
                for (var i = 0; i < adminViews; i++)
                    Add("admin", AnyPatient(rng), SpikeActions.ViewRecord, "10.0.100.5",
                        RandomTime(rng, day, 9, 17), 1);
            }

            // Patients look at their own record now and then, any day, daytime or evening.
            for (var p = 1; p <= 3; p++)
            {
                if (rng.NextDouble() < 0.25)
                    Add($"patient.{p:00}", p * 10, SpikeActions.ViewRecord, $"10.1.0.{p}",
                        RandomTime(rng, day, 8, 22), 1);
            }
        }

        // ---------- Traps: unusual-looking but legitimate, must NOT alert ----------

        // Busy clinic day: dr.03 on day 2 sees about 70 patients, evenly spread (no burst).
        for (var i = 0; i < 70; i++)
            Add(DoctorId(3), OwnPatient(rng, 3), SpikeActions.ViewRecord, DoctorIp(3),
                Start.AddDays(2).AddHours(8).AddSeconds(i * 515 + rng.Next(0, 120)), 1, "TRAP_BUSY_DAY");

        // Night-shift doctor: dr.08 works 20:00-06:00 on five nights, own patients only.
        foreach (var day in new[] { 0, 1, 2, 7, 8 })
        {
            var views = rng.Next(10, 21);
            for (var i = 0; i < views; i++)
                Add(DoctorId(8), OwnPatient(rng, 8), SpikeActions.ViewRecord, DoctorIp(8),
                    RandomTime(rng, day, 20, 30), 1, "TRAP_NIGHT_SHIFT");
        }

        // ---------- Attacks: must alert ----------

        // Denied spree: dr.06, day 3, 11:20. 12 requests for patients that are not theirs.
        for (var i = 0; i < 12; i++)
            Add(DoctorId(6), NotOwnPatient(rng, 6), SpikeActions.UnauthorizedAccess, DoctorIp(6),
                Start.AddDays(3).AddHours(11).AddMinutes(20).AddSeconds(i * 40 + rng.Next(0, 20)), 0, "DENIED_SPREE");

        // Failed logins then success: dr.04, day 4, 11:00. 8 failures from a new IP, then 15 reads from it.
        for (var i = 0; i < 8; i++)
            Add(DoctorId(4), null, SpikeActions.LoginFail, AttackerIpA,
                Start.AddDays(4).AddHours(11).AddSeconds(i * 30 + rng.Next(0, 15)), 0, "FAILED_LOGINS");
        for (var i = 0; i < 15; i++)
            Add(DoctorId(4), AnyPatient(rng), SpikeActions.ViewRecord, AttackerIpA,
                Start.AddDays(4).AddHours(11).AddMinutes(5).AddSeconds(rng.Next(0, 600)), 1, "FAILED_LOGINS");

        // Bulk read: dr.05, day 8, 14:10. 250 records in 4.5 minutes (the #12 demo).
        for (var i = 0; i < 250; i++)
            Add(DoctorId(5), AnyPatient(rng), SpikeActions.ViewRecord, DoctorIp(5),
                Start.AddDays(8).AddHours(14).AddMinutes(10).AddSeconds(rng.Next(0, 270)), 1, "BULK_READ");

        // Export spree: dr.02, day 10, 16:00. 4 bulk exports in 50 minutes, all blocked.
        for (var i = 0; i < 4; i++)
            Add(DoctorId(2), null, SpikeActions.BulkExportBlocked, DoctorIp(2),
                Start.AddDays(10).AddHours(16).AddMinutes(i * 12 + rng.Next(0, 5)), rng.Next(400, 801), "EXPORT_SPREE");

        // Off-hours snooping: dr.01, day 10, 03:10. 35 reads of random patients at night.
        for (var i = 0; i < 35; i++)
            Add(DoctorId(1), AnyPatient(rng), SpikeActions.ViewRecord, DoctorIp(1),
                Start.AddDays(10).AddHours(3).AddMinutes(10).AddSeconds(rng.Next(0, 1800)), 1, "OFF_HOURS_SNOOPING");

        // New IP plus volume: dr.07, day 11, 15:00. 90 reads in 20 minutes from an unknown IP.
        for (var i = 0; i < 90; i++)
            Add(DoctorId(7), AnyPatient(rng), SpikeActions.ViewRecord, AttackerIpB,
                Start.AddDays(11).AddHours(15).AddSeconds(rng.Next(0, 1200)), 1, "NEW_IP_VOLUME");

        // Slow leak: dr.06, days 7-11. A few extra reads of other doctors' patients, growing every day.
        for (var k = 0; k < 5; k++)
        {
            var extra = 6 + 6 * k;   // 6, 12, 18, 24, 30
            for (var i = 0; i < extra; i++)
                Add(DoctorId(6), NotOwnPatient(rng, 6), SpikeActions.ViewRecord, DoctorIp(6),
                    RandomTime(rng, 7 + k, 8, 18), 1, "SLOW_LEAK");
        }

        // ---------- Sort, number, build the answer key ----------
        var ordered = drafts
            .OrderBy(d => d.Time)
            .ThenBy(d => d.UserId, StringComparer.Ordinal)
            .ThenBy(d => d.Action, StringComparer.Ordinal)
            .ToList();

        var events = new List<SpikeAuditEvent>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var d = ordered[i];
            events.Add(new SpikeAuditEvent(i + 1, d.UserId, d.PatientId, d.Action, d.Ip, d.Time, d.Count));
        }

        var answers = ordered
            .Select((d, i) => (Item: d, Id: (long)(i + 1)))
            .Where(x => x.Item.Tag is not null)
            .GroupBy(x => x.Item.Tag!)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var (kind, expectAlert) = Scenarios[g.Key];
                return new AnswerKeyEntry(
                    g.Key, kind, expectAlert,
                    g.First().Item.UserId,
                    g.Min(x => x.Item.Time),
                    g.Max(x => x.Item.Time),
                    g.Select(x => x.Id).ToArray());
            })
            .ToList();

        return (events, answers);
    }

    /// <summary>Writes audit-sample.json (one event per line) and audit-sample.answers.json.</summary>
    public static void WriteFixtures(string folder)
    {
        Directory.CreateDirectory(folder);
        var (events, answers) = Generate();

        var compact = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        File.WriteAllText(
            Path.Combine(folder, "audit-sample.json"),
            "[\n" + string.Join(",\n", events.Select(e => JsonSerializer.Serialize(e, compact))) + "\n]\n");

        var pretty = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, NewLine = "\n" };

        File.WriteAllText(
            Path.Combine(folder, "audit-sample.answers.json"),
            JsonSerializer.Serialize(answers, pretty) + "\n");
    }

    // ---------- helpers ----------

    private static string DoctorId(int n) => $"dr.{n:00}";

    private static string DoctorIp(int n) => $"10.0.{n}.{20 + n}";

    // Doctor n owns the patients whose (id - 1) % 8 == n - 1, an even split of the 3,200 seeded patients.
    private static int OwnPatient(Random rng, int doctor) => doctor + DoctorCount * rng.Next(0, PatientCount / DoctorCount);

    /// <summary>
    /// Is this patient assigned to this user? Only doctors have assigned patients (same split as above).
    /// In the real app this is Patient.AssignedDoctorId.
    /// </summary>
    public static bool IsAssigned(string userId, int patientId)
        => !userId.StartsWith("dr.") || (patientId - 1) % DoctorCount == int.Parse(userId[3..]) - 1;

    private static int AnyPatient(Random rng) => rng.Next(1, PatientCount + 1);

    private static int NotOwnPatient(Random rng, int doctor)
    {
        int patient;
        do
        {
            patient = AnyPatient(rng);
        } while ((patient - 1) % DoctorCount == doctor - 1);
        return patient;
    }

    // A random moment on the given day between two hours (hours may go past 24 for night shifts).
    private static DateTime RandomTime(Random rng, int day, double fromHour, double toHour)
        => Start.AddDays(day).AddSeconds(rng.Next((int)(fromHour * 3600), (int)(toHour * 3600)));
}