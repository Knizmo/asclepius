using System.ComponentModel.DataAnnotations;
using Asclepius.Models;
using Asclepius.Services.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Asclepius.Areas.Identity.Pages.Account;

/// <summary>
/// Replaces the Identity UI login page for one reason: the packaged page calls
/// PasswordSignInAsync(..., lockoutOnFailure: false), so failed passwords never count and
/// the lockout policy in Program.cs never fires. This page passes true, and it also reports
/// a watchdog suspension instead of a generic "invalid login".
/// </summary>
[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ILogger<LoginModel> _logger;
    private readonly IAuditLogService _audit;

    public LoginModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> users,
        ILogger<LoginModel> logger,
        IAuditLogService audit)
    {
        _signInManager = signInManager;
        _users = users;
        _logger = logger;
        _audit = audit;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember me?")]
        public bool RememberMe { get; set; }
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid) return Page();

        // lockoutOnFailure: true is the point of this page — 5 bad passwords lock the account.
        var result = await _signInManager.PasswordSignInAsync(
            Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("User {Email} logged in.", Input.Email);
            return LocalRedirect(returnUrl);
        }

        // Every failure below is a LOGIN_FAIL row: the real account if the email exists, the anonymous actor if not.
        var account = await _users.FindByEmailAsync(Input.Email);
        await _audit.LogAsync(AuditActions.LoginFail, userId: account?.Id);

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Account {Email} locked out after repeated failed passwords.", Input.Email);
            ModelState.AddModelError(string.Empty, "Too many failed attempts. This account is locked for 15 minutes.");
            return Page();
        }

        if (result.IsNotAllowed)
        {
            // Only reachable through AsclepiusSignInManager.CanSignInAsync returning false.
            var user = await _users.FindByEmailAsync(Input.Email);
            if (user is { IsSecurityLocked: true })
            {
                _logger.LogWarning("Suspended account {Email} tried to log in.", Input.Email);
                ModelState.AddModelError(string.Empty, "This account is suspended by the security watchdog. Contact an administrator.");
                return Page();
            }

            ModelState.AddModelError(string.Empty, "This account is not allowed to sign in.");
            return Page();
        }

        _logger.LogWarning("Failed password for {Email}.", Input.Email);
        ModelState.AddModelError(string.Empty, "Invalid login attempt.");
        return Page();
    }
}
