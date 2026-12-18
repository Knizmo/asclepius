using Asclepius.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Asclepius.Services.Audit;

/// <summary>
/// Refuses to save any change that edits or deletes an existing AuditLogs row. New rows are fine, and so is
/// setting IsScanned / ScannedAt, because the watchdog (#9) does that. Limit: ExecuteUpdate, ExecuteDelete and
/// raw SQL skip this check, so the database itself still needs a permission or trigger to be tamper-proof.
/// </summary>
public sealed class AuditLogAppendOnlyInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Check(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Check(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Check(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<AuditLog>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException("AuditLogs is append-only: rows cannot be deleted.");
            }

            if (entry.State == EntityState.Modified && entry.Properties.Any(p =>
                    p.IsModified && p.Metadata.Name is not (nameof(AuditLog.IsScanned) or nameof(AuditLog.ScannedAt))))
            {
                throw new InvalidOperationException("AuditLogs is append-only: only IsScanned and ScannedAt may change.");
            }
        }
    }
}
