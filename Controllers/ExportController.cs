using System.Security.Claims;
using Asclepius.Services.Audit;
using Asclepius.Services.DLP;
using Asclepius.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Asclepius.Controllers;

/// <summary>Masked exports of the doctor's own patients, limited in size and per hour (#10).</summary>
[Authorize(Policy = Policies.DoctorOnly)]
public class ExportController(
    SafeExportService exports, DownloadRateLimiter limiter, IAuditLogService audit) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Download(int count, string format = "csv")
    {
        count = Math.Max(1, count);
        var doctorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (!limiter.Allow(doctorId, count))
        {
            // Three of these in one hour and the watchdog (#9) locks the account.
            await audit.LogAsync(AuditActions.BulkExportBlocked, recordsAffected: count);
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ViewData["Blocked"] = true;
            return View(nameof(Index));
        }

        var rows = await exports.GetRowsAsync(doctorId, count);
        await audit.LogAsync(AuditActions.SafeExport, recordsAffected: rows.Count);
        return format == "pdf"
            ? File(ExportPdf.Create(rows), "application/pdf", "patients-masked.pdf")
            : File(SafeExportService.ToCsv(rows), "text/csv; charset=utf-16", "patients-masked.csv");

    }
}
