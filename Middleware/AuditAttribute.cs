namespace Asclepius.Middleware;

/// <summary>
/// Marks a controller or action whose successful calls must be written to AuditLogs by
/// AuditCaptureMiddleware. Use a constant from <c>AuditActions</c>.
/// The patient is read from a route value named <c>patientId</c>; without one the row has no patient.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AuditAttribute(string action) : Attribute
{
    public string Action { get; } = action;
}
