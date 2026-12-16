using Asclepius.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Asclepius.Controllers;

/// <summary>
/// Account plumbing that the Identity UI pages do not cover.
/// The sign-in / register / logout pages themselves come from the Identity UI package.
/// </summary>
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;

    public AccountController(UserManager<ApplicationUser> users)
    {
        _users = users;
    }

    /// <summary>
    /// Where the cookie handler sends a signed-in user who lacks the role for a page.
    /// Anonymous, because the user is by definition already authenticated (or about to be).
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> AccessDenied(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (User.Identity?.IsAuthenticated == true)
        {
            var user = await _users.GetUserAsync(User);
            ViewData["Role"] = user?.Role ?? "unknown";
        }

        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    /// <summary>
    /// Read-only view of the signed-in account: role property, Identity roles and claims.
    /// Handy while building #8/#11 to confirm which role actually reached the page.
    /// </summary>
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        ViewData["Email"] = user.Email;
        ViewData["FullName"] = user.FullName;
        ViewData["RoleProperty"] = user.Role;
        ViewData["IdentityRoles"] = await _users.GetRolesAsync(user);
        ViewData["Claims"] = User.Claims.Select(c => $"{c.Type} = {c.Value}").ToList();
        ViewData["IsSecurityLocked"] = user.IsSecurityLocked;
        ViewData["LockoutEnd"] = user.LockoutEnd;

        return View();
    }
}
