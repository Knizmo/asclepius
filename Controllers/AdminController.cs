using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Asclepius.Services.Security;

namespace Asclepius.Controllers;

/// <summary>
/// Admin-only area. Placeholder for #11 (security dashboard: alerts, audit table, lock/unlock).
/// Exists now so the AdminOnly policy has a real endpoint to protect and to smoke-test RBAC.
/// </summary>
[Authorize(Policy = Policies.AdminOnly)]
public class AdminController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();
}
