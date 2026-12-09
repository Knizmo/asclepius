namespace Asclepius.Models;

public class SecurityAlert
{
    public int Id { get; set; }
    public Guid TargetUserId { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public double AnomalyScore { get; set; }
    public bool IsResolved { get; set; }
    public DateTime DetectedAt { get; set; }
    public string Status { get; set; } = "Open";

    public ApplicationUser? TargetUser { get; set; }
}
