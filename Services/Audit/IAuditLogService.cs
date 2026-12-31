namespace Asclepius.Services.Audit;

public interface IAuditLogService
{
    /// <summary>
    /// Appends one row to AuditLogs. Never throws: if the write fails the error goes to the log and the
    /// calling request carries on. The actor is <paramref name="userId"/> when given, otherwise the signed-in
    /// user of the current request, otherwise the reserved anonymous account.
    /// </summary>
    Task LogAsync(string action, int? patientId = null, int recordsAffected = 1, Guid? userId = null, Guid? targetUserId = null);
}
