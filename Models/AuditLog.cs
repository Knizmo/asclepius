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

    /// <summary>Target account for administrative actions such as ACCOUNT_LOCKED (#11).</summary>
    public Guid? TargetUserId { get; set; }

    /// <summary>Watchdog marker: false until the AI watchdog has evaluated this row (#7).</summary>
    public bool IsScanned { get; set; }

    /// <summary>When the watchdog evaluated the row. Null while unscanned; gives detection latency.</summary>
    public DateTime? ScannedAt { get; set; }

    public ApplicationUser? User { get; set; }
    public ApplicationUser? TargetUser { get; set; }
    public Patient? Patient { get; set; }
}
