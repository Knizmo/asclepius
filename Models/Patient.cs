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

    public ApplicationUser? AssignedDoctor { get; set; }
    public ICollection<MedicalRecord> MedicalRecords { get; set; } = new List<MedicalRecord>();
}
