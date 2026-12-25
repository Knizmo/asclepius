using Asclepius.Data;
using Asclepius.Models;
using Asclepius.Models.ViewModels.Admin;
using Asclepius.Services.Audit;
using Asclepius.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Asclepius.Controllers;

/// <summary>
/// Admin-only security operations (#11): alert feed, audit trail, and account lock/unlock.
/// Every route inherits the AdminOnly policy; non-admins are redirected to the 403 page.
/// </summary>
[Authorize(Policy = Policies.AdminOnly)]
public class AdminController : Controller
{
    private const int AlertsPageSize = 25;
    private const int LogsPageSize = 50;
    private const int AccountsPageSize = 20;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAuditLogService _audit;

    public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> users, IAuditLogService audit)
    {
        _db = db;
        _users = users;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var model = new AdminDashboardViewModel(
            ActiveAlerts: await _db.SecurityAlerts.AsNoTracking().CountAsync(a => !a.IsResolved),
            HighSeverityAlerts: await _db.SecurityAlerts.AsNoTracking()
                .CountAsync(a => !a.IsResolved && (a.Severity == "High" || a.Severity == "Critical")),
            LockedAccounts: await _db.Users.AsNoTracking().CountAsync(u => u.IsSecurityLocked && u.Id != AnonymousActor.Id),
            AuditEvents24h: await _db.AuditLogs.AsNoTracking().CountAsync(a => a.Timestamp >= now.AddHours(-24)),
            RecentAlerts: await _db.SecurityAlerts.AsNoTracking()
                .Include(a => a.TargetUser)
                .OrderByDescending(a => a.DetectedAt)
                .Take(6)
                .ToListAsync(),
            RecentLogs: await _db.AuditLogs.AsNoTracking()
                .Include(a => a.User)
                .OrderByDescending(a => a.Timestamp)
                .ThenByDescending(a => a.Id)
                .Take(10)
                .ToListAsync());

        return View("~/Views/Admin/Index.cshtml", model);
    }

    [HttpGet]
    public async Task<IActionResult> Alerts(string? severity = null, string? status = null, int page = 1)
    {
        page = Math.Max(1, page);
        var query = _db.SecurityAlerts.AsNoTracking().Include(a => a.TargetUser).AsQueryable();

        if (!string.IsNullOrWhiteSpace(severity))
        {
            var s = severity.Trim().ToLower();
            query = query.Where(a => a.Severity.ToLower() == s);
        }

        if (string.Equals(status, "open", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(a => !a.IsResolved);
        }
        else if (string.Equals(status, "resolved", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(a => a.IsResolved);
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)AlertsPageSize));
        page = Math.Min(page, totalPages);

        var alerts = await query
            .OrderByDescending(a => a.DetectedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * AlertsPageSize)
            .Take(AlertsPageSize)
            .ToListAsync();

        return View("~/Views/Admin/Alerts.cshtml", new AlertListViewModel
        {
            Severity = severity,
            Status = status,
            Page = page,
            TotalPages = totalPages,
            TotalCount = total,
            Alerts = alerts
        });
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs(
        Guid? userId = null, int? patientId = null, string? actionType = null,
        DateTime? from = null, DateTime? to = null, int page = 1)
    {
        page = Math.Max(1, page);
        var query = _db.AuditLogs.AsNoTracking()
            .Include(a => a.User)
            .Include(a => a.TargetUser)
            .AsQueryable();

        if (userId is not null) query = query.Where(a => a.UserId == userId);
        if (patientId is not null) query = query.Where(a => a.PatientIdAccessed == patientId);
        if (!string.IsNullOrWhiteSpace(actionType)) query = query.Where(a => a.ActionType == actionType);
        if (from is not null) query = query.Where(a => a.Timestamp >= from.Value.Date);
        if (to is not null) query = query.Where(a => a.Timestamp < to.Value.Date.AddDays(1));

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)LogsPageSize));
        page = Math.Min(page, totalPages);

        var logs = await query
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * LogsPageSize)
            .Take(LogsPageSize)
            .ToListAsync();

        var users = await _db.Users.AsNoTracking()
            .OrderBy(u => u.Email)
            .Select(u => new UserFilterOption(u.Id, u.Email, u.FullName, u.Role))
            .ToListAsync();

        return View("~/Views/Admin/AuditLogs.cshtml", new AuditLogListViewModel
        {
            UserId = userId,
            PatientId = patientId,
            ActionType = actionType,
            From = from,
            To = to,
            Page = page,
            TotalPages = totalPages,
            TotalCount = total,
            Logs = logs,
            Users = users
        });
    }

    [HttpGet]
    public async Task<IActionResult> Accounts(string? q = null, int page = 1)
    {
        page = Math.Max(1, page);
        var query = _db.Users.AsNoTracking().Where(u => u.Id != AnonymousActor.Id);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => (u.Email != null && u.Email.Contains(term)) || u.FullName.Contains(term));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)AccountsPageSize));
        page = Math.Min(page, totalPages);

        var users = await query
            .OrderBy(u => u.Role)
            .ThenBy(u => u.Email)
            .Skip((page - 1) * AccountsPageSize)
            .Take(AccountsPageSize)
            .ToListAsync();

        var links = await _db.Patients.AsNoTracking()
            .Where(p => p.LinkedUserId != null)
            .ToDictionaryAsync(p => p.LinkedUserId!.Value, p => p.Id);

        return View("~/Views/Admin/Accounts.cshtml", new AccountsViewModel
        {
            Query = q,
            Page = page,
            TotalPages = totalPages,
            TotalCount = total,
            Users = users,
            LinkedPatients = links
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LockAccount(Guid id, string? q = null, int page = 1)
    {
        var me = await _users.GetUserAsync(User);
        var user = await _users.FindByIdAsync(id.ToString());

        if (user is null) return NotFound();
        if (user.Id == AnonymousActor.Id)
        {
            TempData["Error"] = "The reserved anonymous audit actor cannot be locked.";
            return RedirectToAction(nameof(Accounts), new { q, page });
        }
        if (me is not null && user.Id == me.Id)
        {
            TempData["Error"] = "You cannot lock your own account from this screen.";
            return RedirectToAction(nameof(Accounts), new { q, page });
        }

        user.IsSecurityLocked = true;
        user.LockedAt = DateTime.UtcNow;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);

        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            TempData["Error"] = "Lock failed: " + string.Join("; ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Accounts), new { q, page });
        }

        // Rotate the security stamp so existing cookies stop validating on the next check.
        await _users.UpdateSecurityStampAsync(user);
        await _audit.LogAsync(AuditActions.AccountLocked, targetUserId: user.Id);

        TempData["Status"] = $"{user.Email} locked. The account is suspended and cannot sign in.";
        return RedirectToAction(nameof(Accounts), new { q, page });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlockAccount(Guid id, string? q = null, int page = 1)
    {
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        if (user.Id == AnonymousActor.Id)
        {
            TempData["Error"] = "The reserved anonymous audit actor cannot be modified.";
            return RedirectToAction(nameof(Accounts), new { q, page });
        }

        user.IsSecurityLocked = false;
        user.LockedAt = null;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;

        // Unlocking closes the user's open alerts so a repeated attack can raise a fresh one (#9/#12).
        var openAlerts = await _db.SecurityAlerts
            .Where(a => a.TargetUserId == user.Id && !a.IsResolved)
            .ToListAsync();
        foreach (var alert in openAlerts)
        {
            alert.IsResolved = true;
            alert.Status = "Resolved";
        }

        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            TempData["Error"] = "Unlock failed: " + string.Join("; ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Accounts), new { q, page });
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync(AuditActions.AccountUnlocked, targetUserId: user.Id);

        TempData["Status"] = $"{user.Email} unlocked. The account can sign in again.";
        return RedirectToAction(nameof(Accounts), new { q, page });
    }
}
