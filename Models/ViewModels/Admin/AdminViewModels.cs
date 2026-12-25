using Asclepius.Models;

namespace Asclepius.Models.ViewModels.Admin;

public sealed record UserFilterOption(Guid Id, string? Email, string FullName, string Role);

public sealed record AdminDashboardViewModel(
    int ActiveAlerts,
    int HighSeverityAlerts,
    int LockedAccounts,
    int AuditEvents24h,
    IReadOnlyList<SecurityAlert> RecentAlerts,
    IReadOnlyList<AuditLog> RecentLogs);

public sealed class AuditLogListViewModel
{
    public Guid? UserId { get; init; }
    public int? PatientId { get; init; }
    public string? ActionType { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public required IReadOnlyList<AuditLog> Logs { get; init; }
    public required IReadOnlyList<UserFilterOption> Users { get; init; }
}

public sealed class AlertListViewModel
{
    public string? Severity { get; init; }
    public string? Status { get; init; }
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public required IReadOnlyList<SecurityAlert> Alerts { get; init; }
}

public sealed class AccountsViewModel
{
    public string? Query { get; init; }
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
    public required IReadOnlyList<ApplicationUser> Users { get; init; }
    public required IReadOnlyDictionary<Guid, int> LinkedPatients { get; init; }
}
