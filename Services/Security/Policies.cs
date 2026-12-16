using Microsoft.AspNetCore.Authorization;

namespace Asclepius.Services.Security;

/// <summary>
/// Named authorization policies. Controllers should reference these constants instead of
/// hard-coding role strings, so a role rename is a one-line change.
/// </summary>
public static class Policies
{
    /// <summary>Admin only — security dashboard, account management (#11).</summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>Doctors only — assigned patient charts.</summary>
    public const string DoctorOnly = "DoctorOnly";

    /// <summary>Patients only — their own record.</summary>
    public const string PatientOnly = "PatientOnly";

    /// <summary>Admin or Doctor — anyone who may look at clinical data.</summary>
    public const string ClinicalStaff = "ClinicalStaff";

    /// <summary>Any signed-in user, regardless of role.</summary>
    public const string AuthenticatedUser = "AuthenticatedUser";

    public static IServiceCollection AddAsclepiusAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            // Secure by default: an endpoint needs an explicit [AllowAnonymous] to be public.
            // Identity's own pages already carry it, Home is marked in HomeController.
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            options.AddPolicy(AdminOnly, policy => policy.RequireRole(Roles.Admin));
            options.AddPolicy(DoctorOnly, policy => policy.RequireRole(Roles.Doctor));
            options.AddPolicy(PatientOnly, policy => policy.RequireRole(Roles.Patient));
            options.AddPolicy(ClinicalStaff, policy => policy.RequireRole(Roles.Admin, Roles.Doctor));
            options.AddPolicy(AuthenticatedUser, policy => policy.RequireAuthenticatedUser());
        });

        return services;
    }
}
