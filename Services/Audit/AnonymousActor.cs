using Asclepius.Models;
using Microsoft.AspNetCore.Identity;

namespace Asclepius.Services.Audit;

/// <summary>
/// AuditLogs.UserId must point at a real user. Requests with nobody signed in (an anonymous visitor,
/// a login attempt with an unknown email) are written under this one reserved account, so they
/// still appear in the audit trail with a clear actor.
/// The account can never sign in: no password, and it is security-locked.
/// Its Role column reads "Anonymous", but that is only text, not an Identity role:
/// never add it to AspNetRoles or Roles.All.
/// </summary>
public static class AnonymousActor
{
    public static readonly Guid Id = new("00000000-0000-0000-0000-00000000a0a0");
    public const string Email = "anonymous@asclepius.invalid";
    public const string Role = "Anonymous";

    /// <summary>Creates the account once; safe to call on every startup.</summary>
    public static async Task EnsureAsync(UserManager<ApplicationUser> users)
    {
        if (await users.FindByIdAsync(Id.ToString()) is not null) return;

        var result = await users.CreateAsync(new ApplicationUser
        {
            Id = Id,
            UserName = Email,
            Email = Email,
            FullName = "Anonymous (not signed in)",
            Role = Role,
            IsSecurityLocked = true,
            LockedAt = DateTime.UtcNow,
            LockoutEnabled = true,
            LockoutEnd = DateTimeOffset.UtcNow.AddYears(100)
        });

        // Two app instances starting together can both reach this line; the loser just re-checks.
        if (!result.Succeeded && await users.FindByIdAsync(Id.ToString()) is null)
            throw new InvalidOperationException(
                "Could not create the anonymous audit actor: " + string.Join("; ", result.Errors.Select(e => e.Description)));
    }
}
