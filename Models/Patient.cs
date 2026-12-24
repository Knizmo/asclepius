namespace Asclepius.Models;

public class Patient
{
    public int Id { get; set; }
    public string NationalIdHash { get; set; } = string.Empty;
    public string EncryptedNationalId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string BloodType { get; set; } = string.Empty;
    public Guid AssignedDoctorId { get; set; }

    /// <summary>
    /// Optional link to the patient's login account. Null for the synthetic records that do not
    /// have a portal account; unique when set so one account maps to one patient (#8).
    /// </summary>
    public Guid? LinkedUserId { get; set; }

    public ApplicationUser? AssignedDoctor { get; set; }
    public ApplicationUser? LinkedUser { get; set; }
    public ICollection<MedicalRecord> MedicalRecords { get; set; } = new List<MedicalRecord>();
}
