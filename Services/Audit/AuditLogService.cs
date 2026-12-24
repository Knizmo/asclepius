using System.Security.Claims;
using Asclepius.Data;
using Asclepius.Models;

namespace Asclepius.Services.Audit;

public sealed class AuditLogService : IAuditLogService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHttpContextAccessor _http;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(IServiceScopeFactory scopes, IHttpContextAccessor http, ILogger<AuditLogService> logger)
    {
        _scopes = scopes;
        _http = http;
        _logger = logger;
    }

    public async Task LogAsync(string action, int? patientId = null, int recordsAffected = 1, Guid? userId = null, Guid? targetUserId = null)
    {
        try
        {
            var context = _http.HttpContext;
            var signedIn = Guid.TryParse(context?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (Guid?)null;

            // A separate scope = a separate DbContext: saving the audit row cannot flush half-finished changes of
            // the request's own context, and a failing audit save cannot break it either.
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            db.AuditLogs.Add(new AuditLog
            {
                UserId = userId ?? signedIn ?? AnonymousActor.Id,
                PatientIdAccessed = patientId,
                ActionType = action,
                IpAddress = context?.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                Timestamp = DateTime.UtcNow,
                RecordsAffectedCount = recordsAffected,
                TargetUserId = targetUserId
                // IsScanned stays false: only the watchdog sets it.
            });

            // No cancellation token on purpose: a client that disconnects must not cancel its own audit row.
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Audit write failed for {Action}; the request continues.", action);
        }
    }
}
