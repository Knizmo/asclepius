namespace Asclepius.Models;

public class MedicalRecord
{
    public int Id { get; set; }
    public int PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public string EncryptedDiagnosis { get; set; } = string.Empty;
    public string EncryptedPrescription { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public Patient? Patient { get; set; }
    public ApplicationUser? Doctor { get; set; }
}
