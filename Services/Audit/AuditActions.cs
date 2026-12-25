namespace Asclepius.Services.Audit;

/// <summary>
/// The ten ActionType values written to AuditLogs. Spelled exactly as docs/SCHEMA.md and the
/// seeded data spell them, so the watchdog rules can match on them.
/// </summary>
public static class AuditActions
{
    public const string ViewRecord = "VIEW_RECORD";
    public const string EditRecord = "EDIT_RECORD";
    public const string SafeExport = "SAFE_EXPORT";
    public const string BulkExport = "BULK_EXPORT";
    public const string BulkExportBlocked = "BULK_EXPORT_BLOCKED";
    public const string LoginFail = "LOGIN_FAIL";
    public const string UnauthorizedAccess = "UNAUTHORIZED_ACCESS";
    public const string AccountLocked = "ACCOUNT_LOCKED";
    public const string AccountUnlocked = "ACCOUNT_UNLOCKED";
    public const string AttackSimulation = "ATTACK_SIMULATION";

    public static readonly string[] All =
    [
        ViewRecord, EditRecord, SafeExport, BulkExport, BulkExportBlocked,
        LoginFail, UnauthorizedAccess, AccountLocked, AccountUnlocked, AttackSimulation
    ];
}
