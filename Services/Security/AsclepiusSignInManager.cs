using Asclepius.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Asclepius.Services.Security;

/// <summary>
/// Blocks sign-in for accounts the AI watchdog has suspended.
/// Identity's own lockout (<see cref="IdentityUser.LockoutEnd"/>) is separate: that one is driven by
/// password failures, this one by <see cref="ApplicationUser.IsSecurityLocked"/> set in #9.
/// </summary>
public sealed class AsclepiusSignInManager : SignInManager<ApplicationUser>
{
    public AsclepiusSignInManager(
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
    }

    public override async Task<bool> CanSignInAsync(ApplicationUser user)
    {
        if (user.IsSecurityLocked)
        {
            // Deliberately the same generic outcome as a bad password: do not tell an attacker
            // that the account exists and was suspended.
            Logger.LogWarning(
                "Sign-in refused for {UserId}: account suspended by security at {LockedAt}.",
                user.Id,
                user.LockedAt);
            return false;
        }

        return await base.CanSignInAsync(user);
    }
}
