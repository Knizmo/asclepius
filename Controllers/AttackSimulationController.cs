using Asclepius.Data;
using Asclepius.Models;
using Asclepius.Services.Audit;
using Asclepius.Services.DLP;
using Asclepius.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Asclepius.Controllers;

/// <summary>
/// Demo only (#12): writes the audit rows a real data theft would leave, so the watchdog can react live.
/// Every row has the IP address "simulation". No patient data is copied or sent anywhere.
/// </summary>
[Authorize(Policy = Policies.AdminOnly)]
public class AttackSimulationController(
    ApplicationDbContext db, DownloadRateLimiter limiter, IAuditLogService audit, IWebHostEnvironment env) : Controller
{
    private const string Target = "dr.05@asclepius.local";
    private const string FakeIp = "simulation";
    private const int Reads = 250;
    private const int Exports = 3;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Run()
    {
        // It writes false activity under a doctor's name, so it must never exist in production.
        if (!env.IsDevelopment()) return NotFound();

        var doctor = await db.Users.SingleAsync(u => u.Email == Target);
        if (doctor.IsSecurityLocked)
        {
            TempData["SimulationError"] = $"{Target} is still locked. Unlock it on the Accounts page, then try again.";
            return RedirectToAction("Index", "Admin");
        }

        // Who launched it, so nobody blames the doctor later.
        await audit.LogAsync(AuditActions.AttackSimulation, targetUserId: doctor.Id);

        // 250 patient files opened in about one minute.
        var now = DateTime.UtcNow;
        var patientIds = await db.Patients.OrderBy(p => p.Id).Select(p => p.Id).Take(Reads).ToListAsync();
        db.AuditLogs.AddRange(patientIds.Select((id, i) =>
            Row(doctor.Id, AuditActions.ViewRecord, now.AddMilliseconds(-250 * i), 1, id)));

        // Then 3 exports of 250 patients. The real limiter of #10 decides, and it refuses them.
        for (var i = 0; i < Exports; i++)
            if (!limiter.Allow(doctor.Id, Reads))
                db.AuditLogs.Add(Row(doctor.Id, AuditActions.BulkExportBlocked, now, Reads));

        await db.SaveChangesAsync();
        return RedirectToAction("Index", "Admin", new { sim = 1 });
    }

    private static AuditLog Row(Guid userId, string action, DateTime time, int count, int? patientId = null) => new()
    {
        UserId = userId,
        PatientIdAccessed = patientId,
        ActionType = action,
        IpAddress = FakeIp,
        Timestamp = time,
        RecordsAffectedCount = count
    };
}
