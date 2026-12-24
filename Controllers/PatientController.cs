using Asclepius.Data;
using Asclepius.Middleware;
using Asclepius.Models;
using Asclepius.Models.ViewModels;
using Asclepius.Services.Audit;
using Asclepius.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Asclepius.Controllers;

/// <summary>
/// Patient portal (#8). A signed-in patient can open exactly one Patient row: the one whose
/// <see cref="Patient.LinkedUserId"/> is their own account id.
/// </summary>
[Authorize(Policy = Policies.PatientOnly)]
[Route("Patient")]
public class PatientController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditLogService _audit;

    public PatientController(ApplicationDbContext db, UserManager<ApplicationUser> users, IAuditLogService audit)
    {
        _db = db;
        _users = users;
        _audit = audit;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var me = await _users.GetUserAsync(User);
        if (me is null) return Challenge();

        var patientId = await _db.Patients.AsNoTracking()
            .Where(p => p.LinkedUserId == me.Id)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync();

        if (patientId is null)
        {
            return View("~/Views/Clinical/Patient/NoRecord.cshtml");
        }

        return RedirectToAction(nameof(Record), new { patientId = patientId.Value });
    }

    [HttpGet("{patientId:int}")]
    [Audit(AuditActions.ViewRecord)]
    public async Task<IActionResult> Record(int patientId)
    {
        var me = await _users.GetUserAsync(User);
        if (me is null) return Challenge();

        var patient = await _db.Patients.AsNoTracking()
            .Include(p => p.AssignedDoctor)
            .Include(p => p.MedicalRecords)
                .ThenInclude(r => r.Doctor)
            .FirstOrDefaultAsync(p => p.Id == patientId);

        if (patient is null)
        {
            return NotFound();
        }

        if (patient.LinkedUserId != me.Id)
        {
            await _audit.LogAsync(AuditActions.UnauthorizedAccess, patientId);
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("~/Views/Shared/Forbidden.cshtml", new ForbiddenViewModel
            {
                Message = "You can only open your own medical record.",
                Detail = $"Access to patient record #{patientId} was refused and written to the audit log."
            });
        }

        return View("~/Views/Clinical/Patient/Record.cshtml", patient);
    }
}
