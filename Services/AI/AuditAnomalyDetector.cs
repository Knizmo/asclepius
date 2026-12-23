using Asclepius.Models;
using Asclepius.Services.AI.Spike;
using Asclepius.Services.Audit;

namespace Asclepius.Services.AI;

/// <summary>Runs the rules and the ML.NET detector from #4 on real AuditLogs rows, one user at a time.</summary>
public static class AuditAnomalyDetector
{
    private const int LearningDays = 7;

    /// <param name="logs">Recent audit rows, old and new.</param>
    /// <param name="doctorOfPatient">Patient id -> id of the assigned doctor.</param>
    /// <param name="firstSeen">User id -> date of the user's first audit row ever.</param>
    public static List<SpikeAlert> Detect(
        IEnumerable<AuditLog> logs, IReadOnlyDictionary<int, Guid> doctorOfPatient,
        IReadOnlyDictionary<Guid, DateTime> firstSeen)
    {
        var doctors = doctorOfPatient.Values.Select(id => id.ToString()).ToHashSet();
        var alerts = new List<SpikeAlert>();

        // All anonymous visitors share one account, so it has no "normal behaviour" to compare with.
        foreach (var userLogs in logs.Where(l => l.UserId != AnonymousActor.Id).GroupBy(l => l.UserId))
        {
            var events = userLogs.Select(ToEvent).ToList();

            // A new account has no usual hours or known IPs yet, so these two rules would always fire.
            var isNew = events.Max(e => e.Timestamp) - firstSeen[userLogs.Key] < TimeSpan.FromDays(LearningDays);
            alerts.AddRange(RuleDetector.Detect(events)
                .Where(a => !isNew || a.Rule is not ("OFF_HOURS" or "NEW_IP_VOLUME")));

            alerts.AddRange(MlDetector.Detect(events, IsAssigned));
        }

        return alerts;

        // Only doctors have assigned patients. For admins and patients this check does not apply.
        bool IsAssigned(SpikeAuditEvent e) =>
            !doctors.Contains(e.UserId)
            || e.PatientIdAccessed is not int patientId
            || (doctorOfPatient.TryGetValue(patientId, out var doctor) && doctor.ToString() == e.UserId);
    }

    private static SpikeAuditEvent ToEvent(AuditLog l) => new(
        l.Id, l.UserId.ToString(), l.PatientIdAccessed, l.ActionType, l.IpAddress, l.Timestamp, l.RecordsAffectedCount);
}
