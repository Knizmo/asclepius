namespace Asclepius.Services.AI.Spike;

/// <summary>One alert raised by a rule. The text for the LLM is built later from these facts.</summary>
public record SpikeAlert(string Rule, string UserId, DateTime FromUtc, DateTime ToUtc, int Count);

/// <summary>
/// Step 4 of issue #4: simple rules that catch the obvious attacks.
/// The thresholds are first guesses; step 6 tunes them.
/// </summary>
public static class RuleDetector
{
    private const int BaselineDays = 7;   // the first week of data is what counts as "normal" for each user

    public static List<SpikeAlert> Detect(IReadOnlyList<SpikeAuditEvent> events)
    {
        var baselineEnd = events.Min(e => e.Timestamp).Date.AddDays(BaselineDays);
        var alerts = new List<SpikeAlert>();

        foreach (var perUser in events.GroupBy(e => e.UserId))
        {
            var user = perUser.Key;
            var rows = perUser.OrderBy(e => e.Timestamp).ToList();

            var baseline = rows.Where(e => e.Timestamp < baselineEnd).ToList();
            var usualHours = SeenOnTwoDays(baseline, e => e.Timestamp.Hour);
            var knownIps = SeenOnTwoDays(baseline, e => e.IpAddress);

            var reads = rows.Where(e => e.ActionType == SpikeActions.ViewRecord).ToList();

            // BULK_READ: 200+ records read within 5 minutes.
            alerts.AddRange(Bursts("BULK_READ", user, reads, TimeSpan.FromMinutes(5), 200));

            // EXPORT_SPREE: 3+ bulk exports (blocked or not) within 1 hour.
            alerts.AddRange(Bursts("EXPORT_SPREE", user,
                rows.Where(e => e.ActionType is SpikeActions.BulkExport or SpikeActions.BulkExportBlocked).ToList(),
                TimeSpan.FromHours(1), 3));

            // FAILED_LOGINS: 5+ wrong passwords within 5 minutes.
            alerts.AddRange(Bursts("FAILED_LOGINS", user,
                rows.Where(e => e.ActionType == SpikeActions.LoginFail).ToList(),
                TimeSpan.FromMinutes(5), 5));

            // DENIED_SPREE: 5+ refused requests within 10 minutes.
            alerts.AddRange(Bursts("DENIED_SPREE", user,
                rows.Where(e => e.ActionType == SpikeActions.UnauthorizedAccess).ToList(),
                TimeSpan.FromMinutes(10), 5));

            // OFF_HOURS: 10+ reads within 1 hour, at hours this user does not normally work.
            alerts.AddRange(Bursts("OFF_HOURS", user,
                reads.Where(e => !usualHours.Contains(e.Timestamp.Hour)).ToList(),
                TimeSpan.FromHours(1), 10));

            // NEW_IP_VOLUME: 10+ reads within 10 minutes from an IP this user never used before.
            alerts.AddRange(Bursts("NEW_IP_VOLUME", user,
                reads.Where(e => !knownIps.Contains(e.IpAddress)).ToList(),
                TimeSpan.FromMinutes(10), 10));
        }

        return alerts.OrderBy(a => a.FromUtc).ThenBy(a => a.Rule, StringComparer.Ordinal).ToList();
    }

    // One alert per burst: `threshold` events or more inside any `window`. `rows` must be sorted by time.
    private static IEnumerable<SpikeAlert> Bursts(
        string rule, string user, List<SpikeAuditEvent> rows, TimeSpan window, int threshold)
    {
        SpikeAlert? current = null;
        var startIndex = 0;
        var left = 0;

        for (var i = 0; i < rows.Count; i++)
        {
            while (rows[i].Timestamp - rows[left].Timestamp > window) left++;
            if (i - left + 1 < threshold) continue;

            if (current is not null && rows[left].Timestamp <= current.ToUtc)
            {
                // Same burst, still going: stretch the alert instead of raising a new one.
                current = current with { ToUtc = rows[i].Timestamp, Count = i - startIndex + 1 };
            }
            else
            {
                if (current is not null) yield return current;
                startIndex = left;
                current = new SpikeAlert(rule, user, rows[left].Timestamp, rows[i].Timestamp, i - left + 1);
            }
        }

        if (current is not null) yield return current;
    }

    // Values (hours, IPs) seen on at least two different baseline days = "usual" for this user.
    private static HashSet<T> SeenOnTwoDays<T>(List<SpikeAuditEvent> baseline, Func<SpikeAuditEvent, T> key)
        where T : notnull
        => baseline.GroupBy(key)
                   .Where(g => g.Select(e => e.Timestamp.Date).Distinct().Count() >= 2)
                   .Select(g => g.Key)
                   .ToHashSet();
}