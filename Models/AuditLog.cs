namespace Asclepius.Models;

public class AuditLog
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public int? PatientIdAccessed { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int RecordsAffectedCount { get; set; }

    public ApplicationUser? User { get; set; }
    public Patient? Patient { get; set; }
}
