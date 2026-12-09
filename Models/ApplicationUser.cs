using Microsoft.AspNetCore.Identity;

namespace Asclepius.Models;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsSecurityLocked { get; set; }
    public DateTime? LockedAt { get; set; }

    public ICollection<Patient> AssignedPatients { get; set; } = new List<Patient>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    public ICollection<SecurityAlert> SecurityAlerts { get; set; } = new List<SecurityAlert>();
}
