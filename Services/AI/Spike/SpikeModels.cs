namespace Asclepius.Services.AI.Spike;

/// <summary>
/// One audit row. Same fields as the AuditLog table, but standalone,
/// so the spike never touches the database or Identity code.
/// </summary>
public record SpikeAuditEvent(
    long Id,
    string UserId,
    int? PatientIdAccessed,
    string ActionType,
    string IpAddress,
    DateTime Timestamp,
    int RecordsAffectedCount);

/// <summary>
/// The answer key: one entry per trap or attack scenario.
/// Used later to check what the rules and the ML model catch.
/// </summary>
public record AnswerKeyEntry(
    string Scenario,
    string Kind,          // "Trap" (must NOT alert) or "Attack" (must alert)
    bool ExpectAlert,
    string UserId,
    DateTime FromUtc,
    DateTime ToUtc,
    long[] EventIds);

/// <summary>The seven action names already used in docs/SCHEMA.md and the DbSeeder.</summary>
public static class SpikeActions
{
    public const string ViewRecord = "VIEW_RECORD";
    public const string EditRecord = "EDIT_RECORD";
    public const string SafeExport = "SAFE_EXPORT";
    public const string BulkExport = "BULK_EXPORT";
    public const string BulkExportBlocked = "BULK_EXPORT_BLOCKED";
    public const string LoginFail = "LOGIN_FAIL";
    public const string UnauthorizedAccess = "UNAUTHORIZED_ACCESS";
}