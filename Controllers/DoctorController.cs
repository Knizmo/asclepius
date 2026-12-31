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
/// Clinical workspace for doctors (#8). A doctor only ever sees patients where
/// <see cref="Patient.AssignedDoctorId"/> equals their own account id.
/// </summary>
[Authorize(Policy = Policies.DoctorOnly)]
[Route("Doctor")]
public class DoctorController : Controller
{
    private const int PageSize = 20;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditLogService _audit;

    public DoctorController(ApplicationDbContext db, UserManager<ApplicationUser> users, IAuditLogService audit)
    {
        _db = db;
        _users = users;
        _audit = audit;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        var me = await _users.GetUserAsync(User);
        if (me is null) return Challenge();

        page = Math.Max(1, page);
        var query = _db.Patients.AsNoTracking().Where(p => p.AssignedDoctorId == me.Id);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.FullName.Contains(term));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Min(page, totalPages);

        var patients = await query
            .OrderBy(p => p.FullName)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Include(p => p.MedicalRecords)
            .ToListAsync();

        ViewData["Query"] = q;
        ViewData["Page"] = page;
        ViewData["TotalPages"] = totalPages;
        ViewData["TotalCount"] = total;
        return View("~/Views/Clinical/Doctor/Index.cshtml", patients);
    }

    [HttpGet("Patient/{patientId:int}")]
    [Audit(AuditActions.ViewRecord)]
    public async Task<IActionResult> Patient(int patientId)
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

        if (patient.AssignedDoctorId != me.Id)
        {
            // Cross-patient attempt: explicit UNAUTHORIZED_ACCESS row with the targeted patient.
            await _audit.LogAsync(AuditActions.UnauthorizedAccess, patientId);
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("~/Views/Shared/Forbidden.cshtml", new ForbiddenViewModel
            {
                Message = "This patient is not assigned to you.",
                Detail = $"Access to patient record #{patientId} was refused and written to the audit log."
            });
        }

        return View("~/Views/Clinical/Doctor/Patient.cshtml", patient);
    }
}
