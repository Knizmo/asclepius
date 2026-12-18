using Asclepius.Services.Audit;

namespace Asclepius.Middleware;

/// <summary>
/// Writes one AuditLogs row after a request to an endpoint marked with <see cref="AuditAttribute"/> succeeds.
/// Sits after UseAuthorization, so refused requests never get here (those are logged from the cookie events).
/// </summary>
public sealed class AuditCaptureMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAuditLogService audit)
    {
        await next(context);

        // Action-level attribute wins over controller-level: GetMetadata returns the most specific one.
        var marker = context.GetEndpoint()?.Metadata.GetMetadata<AuditAttribute>();
        if (marker is null || context.Response.StatusCode >= 400)
        {
            return;
        }

        int? patientId = int.TryParse(context.Request.RouteValues["patientId"]?.ToString(), out var id) ? id : null;
        await audit.LogAsync(marker.Action, patientId);
    }
}
