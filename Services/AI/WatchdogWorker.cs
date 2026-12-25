using Asclepius.Data;
using Asclepius.Models;
using Asclepius.Services.AI.Spike;
using Asclepius.Services.Audit;
using Asclepius.Services.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Asclepius.Services.AI;

/// <summary>Background loop (#9): scans new audit rows and raises security alerts.</summary>
public class WatchdogWorker(
    IServiceScopeFactory scopes, IHttpClientFactory http, IConfiguration config,
    IOptions<WatchdogOptions> options, ILogger<WatchdogWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds));
        do
        {
            try
            {
                await ScanAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Nothing was saved, so the same rows are scanned again in the next cycle.
                logger.LogError(ex, "Watchdog cycle failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task ScanAsync(CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var newLogs = await db.AuditLogs.Where(l => !l.IsScanned).ToListAsync(ct);
        if (newLogs.Count == 0) return;

        var now = DateTime.UtcNow;
        var since = now.AddDays(-options.Value.HistoryDays);
        var oldLogs = await db.AuditLogs.AsNoTracking()
            .Where(l => l.IsScanned && l.Timestamp >= since).ToListAsync(ct);
        var doctorOfPatient = await db.Patients
            .Select(p => new { p.Id, p.AssignedDoctorId })
            .ToDictionaryAsync(p => p.Id, p => p.AssignedDoctorId, ct);
        var firstSeen = await db.AuditLogs
            .GroupBy(l => l.UserId)
            .Select(g => new { UserId = g.Key, First = g.Min(l => l.Timestamp) })
            .ToDictionaryAsync(g => g.UserId, g => g.First, ct);

        // The history is only for comparison: keep the alerts that contain at least one new row.
        var alerts = AuditAnomalyDetector.Detect(oldLogs.Concat(newLogs), doctorOfPatient, firstSeen)
            .Where(a => newLogs.Any(l => l.UserId.ToString() == a.UserId
                                         && l.Timestamp >= a.FromUtc && l.Timestamp <= a.ToUtc));

        var locked = new List<Guid>();
        foreach (var userAlerts in alerts.GroupBy(a => Guid.Parse(a.UserId)))
        {
            var worst = userAlerts.MaxBy(a => RiskOf(a.Rule).Score)!;
            await RaiseAlertAsync(db, userAlerts.Key, worst, now, ct);
            if (RiskOf(worst.Rule).Severity == "Critical" && await LockAsync(db, userAlerts.Key, now, ct))
                locked.Add(userAlerts.Key);
        }

        foreach (var log in newLogs)
        {
            log.IsScanned = true;
            log.ScannedAt = now;
        }

        // One save = one transaction: alerts, locks and "scanned" marks are stored together or not at all.
        await db.SaveChangesAsync(ct);

        var audit = scope.ServiceProvider.GetRequiredService<IAuditLogService>();
        foreach (var userId in locked)
            await audit.LogAsync(AuditActions.AccountLocked, targetUserId: userId);

        logger.LogInformation("Watchdog scanned {Count} audit rows.", newLogs.Count);
    }

    private async Task RaiseAlertAsync(
        ApplicationDbContext db, Guid userId, SpikeAlert alert, DateTime now, CancellationToken ct)
    {
        var (severity, score) = RiskOf(alert.Rule);

        // An attack lasts several cycles: do not repeat an alert the admin has not handled yet.
        var alreadyOpen = await db.SecurityAlerts.AnyAsync(
            s => s.TargetUserId == userId && !s.IsResolved && s.AnomalyScore >= score, ct);
        if (alreadyOpen) return;

        db.SecurityAlerts.Add(new SecurityAlert
        {
            TargetUserId = userId,
            Severity = severity,
            AnomalyScore = score,
            Reason = await DescribeAsync(alert),
            DetectedAt = now
        });
        logger.LogWarning("Watchdog alert {Severity} {Rule} for user {UserId}.", severity, alert.Rule, userId);
    }

    // The facts always come first. Groq only adds a sentence, and without it the alert is still complete.
    private async Task<string> DescribeAsync(SpikeAlert alert)
    {
        var reason = $"{alert.Rule}: {alert.Count} events, {alert.FromUtc:yyyy-MM-dd HH:mm} to {alert.ToUtc:HH:mm} UTC.";

        var writer = new AlertTextWriter(http.CreateClient(), config["GROQ_API_KEY"], options.Value.GroqModel);
        var text = await writer.WriteAsync(alert);
        if (text.Problem is not null) logger.LogWarning("Groq text not used: {Problem}", text.Problem);
        if (text.FromLlm) reason += " " + text.Text;

        return reason.Length <= 500 ? reason : reason[..500];   // the column holds 500 characters
    }

    private async Task<bool> LockAsync(ApplicationDbContext db, Guid userId, DateTime now, CancellationToken ct)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);

        // An admin only gets the alert: with the admin locked, nobody could unlock accounts.
        if (user.IsSecurityLocked || user.Role == Roles.Admin) return false;

        user.IsSecurityLocked = true;                    // blocks new logins (AsclepiusSignInManager)
        user.LockedAt = now;
        user.SecurityStamp = Guid.NewGuid().ToString();  // makes the cookies already issued invalid
        logger.LogWarning("Watchdog locked user {UserId}.", userId);
        return true;
    }

    private static (string Severity, double Score) RiskOf(string rule) => rule switch
    {
        "BULK_READ" or "EXPORT_SPREE" => ("Critical", 0.95),
        "DENIED_SPREE" or "NEW_IP_VOLUME" => ("High", 0.75),
        _ => ("Medium", 0.5)
    };
}
